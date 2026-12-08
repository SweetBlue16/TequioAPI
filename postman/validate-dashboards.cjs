/* Run after dotnet build. Requires Docker, sqlcmd, Node, and Newman on PATH. */
const { randomBytes, randomUUID } = require('node:crypto');
const { spawn, execFileSync } = require('node:child_process');
const { mkdtempSync, readdirSync, writeFileSync, unlinkSync } = require('node:fs');
const { tmpdir } = require('node:os');
const path = require('node:path');
const { setTimeout: delay } = require('node:timers/promises');

async function main() {
  const root = path.resolve(__dirname, '..');
  const name = 'tequio-das-' + randomUUID();
  const secret = randomBytes(24).toString('hex') + 'aA!';
  const env = { ...process.env, MSSQL_SA_PASSWORD: secret, SQLCMDPASSWORD: secret };
  const working = mkdtempSync(path.join(tmpdir(), 'tequio-dashboards-'));
  const environment = path.join(working, 'newman.json');
  let host;
  let containerCreated = false;
  function run(file, args, options = {}) {
    return execFileSync(file, args, { env, encoding: 'utf8', windowsHide: true, ...options });
  }
  try {
    run('docker', ['run','--rm','--detach','--name',name,'-e','ACCEPT_EULA=Y','-e','MSSQL_SA_PASSWORD',
      '-p','127.0.0.1::1433','mcr.microsoft.com/mssql/server:2022-latest']);
    containerCreated = true;
    const port = run('docker',['port',name,'1433/tcp']).trim().split(':').pop();
    if (!/^\d+$/.test(port)) throw new Error('Invalid isolated SQL port');
    const args = ['-S','127.0.0.1,'+port,'-C','-I','-U','sa','-b','-l','2'];
    let ready = false;
    for (let attempt=0; attempt<60 && !ready; attempt++) {
      try { run('sqlcmd',[...args,'-Q','SELECT 1'],{stdio:'ignore'}); ready=true; }
      catch { await delay(1000); }
    }
    if (!ready) throw new Error('SQL Server failed to start');
    const schema = path.join(root,'database','scripts');
    for (const file of readdirSync(schema).filter(file => /^\d+_.*\.sql$/.test(file)).sort()) {
      const db = file.startsWith('01_') ? 'master' : 'TequioDB';
      run('sqlcmd',[...args,'-d',db,'-i',path.join(schema,file)]);
    }
    const app = path.join(root,'backend','Tequio.Api');
    const auth = randomBytes(24).toString('hex') + 'aA!';
    host = spawn('dotnet',[path.join(app,'bin','Debug','net10.0','Tequio.Api.dll'),'--urls','http://127.0.0.1:0'],{
      cwd:app,windowsHide:true,env:{...process.env,ASPNETCORE_ENVIRONMENT:'Testing',AllowedOrigins__0:'http://127.0.0.1:49637',
        ConnectionStrings__TequioDatabase:`Server=127.0.0.1,${port};Database=TequioDB;User Id=sa;Password=${secret};TrustServerCertificate=true`,
        TEQUIO_JWT_SIGNING_KEY:randomBytes(32).toString('hex'),Jwt__Issuer:'qa',Jwt__Audience:'qa-client',
        MasterAdmin__Email:'master@dashboard.invalid',MasterAdmin__Password:auth,
        Stripe__SecretKey:'sk_test_local',Email__Host:'localhost',Email__Username:'fixture@dashboard.invalid',Email__FromAddress:'fixture@dashboard.invalid',Email__Password:'unused',
        Cloudinary__CloudName:'fixture',Cloudinary__ApiKey:'fixture',Cloudinary__ApiSecret:'unused'}
    });
    host.stderr.resume();
    const baseUrl = await new Promise((resolve,reject)=>{
      const timeout = setTimeout(()=>reject(new Error('API startup timed out')),45000);
      let log='';
      host.stdout.on('data',chunk=>{
        log=(log+chunk).slice(-4000);
        const match=log.match(/Now listening on: (http:\/\/127\.0\.0\.1:\d+)/);
        if(match){clearTimeout(timeout);resolve(match[1]+'/api/v1');}
      });
      host.once('exit',code=>{clearTimeout(timeout);reject(new Error('API exited: '+code));});
    });
    let seedOutput;
    try { seedOutput = run('sqlcmd',[...args,'-d','TequioDB','-h','-1','-W','-i',path.join(__dirname,'dashboards-fixture.sql')])
      ; } catch (error) { throw new Error('SQL fixture failed: '+String(error.stdout)); }
    const ids = seedOutput.trim().split(/\r?\n/).filter(line=>/^\s*\d+\s+\d+\s*$/.test(line)).map(line=>line.trim().split(/\s+/));
    if(ids.length!==2) throw new Error('Expected two fixture producers');
    const variables={baseUrl,password:auth,producerA:ids[0][0],producerB:ids[1][0],batchA:ids[0][1],
      emailA:'a@dashboard.invalid',emailB:'b@dashboard.invalid',emailAdmin:'admin@dashboard.invalid',emailBuyer:'buyer@dashboard.invalid'};
    writeFileSync(environment,JSON.stringify({values:Object.entries(variables).map(([key,value])=>({key,value,enabled:true}))}),{mode:0o600});
    const npm = process.platform==='win32' ? ['cmd.exe',['/d','/c','npm root -g']] : ['npm',['root','-g']];
    const newman = path.join(run(...npm).trim(),'newman','bin','newman.js');
    run(process.execPath,[newman,'run',path.join(__dirname,'dashboards-reports.postman_collection.json'),'-e',environment],{stdio:'inherit'});
    if(process.argv.includes('--system')) {
      const frontend=path.resolve(root,'..','TequioApp');
      run(process.execPath,[path.join(frontend,'tests','system','dashboards.cjs')],{
        cwd:frontend,stdio:'inherit',env:{...env,TEQUIO_TEST_API:baseUrl,TEQUIO_FIXTURE_PASSWORD:auth}
      });
    }
    if(process.argv.includes('--load')) {
      run('docker',['run','--rm','-e','BASE_URL='+baseUrl.replace('127.0.0.1','host.docker.internal').replace('/api/v1',''),
        '-v',path.join(root,'tests','performance','catalog.js')+':/qa.js:ro','grafana/k6:1.5.0','run','/qa.js'],{stdio:'inherit'});
    }
  } finally {
    if(host) host.kill();
    try { unlinkSync(environment); } catch(error) { if(error.code!=='ENOENT') throw error; }
    if(containerCreated) run('docker',['stop',name]);
  }
}
main().catch(error=>{console.error(error.message);process.exitCode=1;});



