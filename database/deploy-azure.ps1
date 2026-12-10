param (
    [Parameter(Mandatory=$true)][string]$Server,
    [Parameter(Mandatory=$true)][string]$Database,
    [Parameter(Mandatory=$true)][string]$User
)

$securePass = Read-Host "Contraseña de Azure SQL" -AsSecureString
$pass = [Runtime.InteropServices.Marshal]::PtrToStringAuto(
    [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePass)
)

$scripts = Get-ChildItem "database/scripts/*.sql" |
    Where-Object { $_.Name -ne "01_InitTequio.sql" } |
    Sort-Object Name

foreach ($file in $scripts) {
    Write-Host "Ejecutando en Azure: $($file.Name)" -ForegroundColor Cyan
    sqlcmd -S $Server -d $Database -U $User -P $pass -i $file.FullName -f 65001 -b
    if ($LASTEXITCODE -ne 0) {
        Write-Host "ERROR en $($file.Name). Ejecución detenida." -ForegroundColor Red
        exit 1
    }
}

Write-Host "Todos los scripts (02 al 55) se ejecutaron correctamente." -ForegroundColor Green