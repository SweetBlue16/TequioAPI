# Tequio API

API REST del sistema web **Tequio**, encargada de la gestión de ventas *crowd-buying* por lotes de pequeños productores artesanales. Desarrollada en **ASP.NET Core (.NET 10)** y **SQL Server** bajo los principios de Clean Architecture.

## Arquitectura del Proyecto

La solución sigue una separación estricta por capas:

```text
├── backend/
│   ├── Tequio.Api/             # Controladores REST, middlewares, validadores y configuración HTTP/Swagger
│   ├── Tequio.Domain/          # Contratos de servicios y repositorios, DTOs, excepciones y lógica de dominio
│   ├── Tequio.Infrastructure/  # Acceso a datos (SQL Server / EF Core), SMTP, Stripe, Cloudinary y reportes PDF
│   └── Tequio.Tests/           # Suite de pruebas unitarias y de integración (xUnit)
└── database/
    ├── docker-compose.yml      # Contenedor local de SQL Server
    └── scripts/                # Scripts DDL, vistas (VW_*) y procedimientos almacenados (USP_*) numerados 01–47
```

- **Controladores:** orquestan peticiones HTTP, autorización por roles mediante JWT y validación de entrada.
- **Servicios:** contienen la lógica de negocio y coordinan notificaciones asíncronas por correo, pagos y reportes.
- **Repositorios y SQL Server:** encapsulan el acceso a datos delegando reglas de inventario, concurrencia y agregaciones a vistas y procedimientos almacenados.

## Requisitos Previos

- .NET 10 SDK
- SQL Server 2022 (instancia local o mediante Docker con `database/docker-compose.yml`)
- Credenciales de desarrollo para:
  - SMTP (con soporte obligatorio para STARTTLS)
  - Stripe Sandbox (clave secreta de pruebas `sk_test_...`)
  - Cloudinary (almacenamiento de imágenes de perfiles y productos)

## Base de Datos

1. Levanta la instancia local de SQL Server (opcional si ya cuentas con una instalación local):

   ```bash
   docker compose -f database/docker-compose.yml up -d
   ```

2. Ejecuta los scripts ubicados en `database/scripts/` en orden numérico estricto, desde `01_InitTequio.sql` hasta `47_USP_ConfirmOrderPayment.sql`.

## Configuración de Secretos y Variables de Entorno

En el entorno `Development`, el proyecto `backend/Tequio.Api` utiliza **.NET User Secrets** (`UserSecretsId: tequio-api-development`). En producción o contenedores, las mismas claves se inyectan como variables de entorno sustituyendo `:` por `__`.

### Variables Requeridas

| Clave de Configuración | Variable de Entorno | Descripción |
| --- | --- | --- |
| `ConnectionStrings:TequioDatabase` | `ConnectionStrings__TequioDatabase` | Cadena de conexión a SQL Server |
| `Jwt:Key` | `TEQUIO_JWT_SIGNING_KEY` | Clave simétrica HMAC-SHA256 de al menos 32 bytes |
| `Jwt:Issuer` | `Jwt__Issuer` | Emisor válido de los tokens JWT |
| `Jwt:Audience` | `Jwt__Audience` | Audiencia válida de los tokens JWT |
| `Email:Host` | `Email__Host` | Servidor SMTP para notificaciones asíncronas |
| `Email:Port` | `Email__Port` | Puerto SMTP (habitualmente `587`) |
| `Email:Username` | `Email__Username` | Usuario de autenticación SMTP |
| `Email:Password` | `Email__Password` | Contraseña o clave de aplicación SMTP |
| `Email:FromAddress` | `Email__FromAddress` | Dirección remitente de correos |
| `Email:UseStartTls` | `Email__UseStartTls` | Debe permanecer en `true` (validado al iniciar) |
| `Stripe:SecretKey` | `Stripe__SecretKey` | Clave secreta de Stripe Sandbox (`sk_test_...`) |
| `AllowedOrigins` | `AllowedOrigins` | Orígenes CORS permitidos separados por coma o arreglo |
| `Swagger:Enabled` | `Swagger__Enabled` | Habilita Swagger fuera de Development (`true` / `false`) |

> **Rotación de clave JWT:** `TEQUIO_JWT_SIGNING_KEY` tiene prioridad sobre `Jwt:Key`. Rotar esta clave invalida los tokens emitidos previamente y exige un nuevo inicio de sesión.

### Ejemplo con .NET User Secrets (Desarrollo Local)

Ejecuta los siguientes comandos desde el directorio `backend/Tequio.Api`:

```bash
dotnet user-secrets set "ConnectionStrings:TequioDatabase" "Server=localhost,1433;Database=TequioDB;User Id=sa;Password=<TU_PASSWORD>;TrustServerCertificate=True;"
dotnet user-secrets set "Jwt:Key" "<CLAVE_ALEATORIA_MINIMO_32_BYTES>"
dotnet user-secrets set "Jwt:Issuer" "TequioApi"
dotnet user-secrets set "Jwt:Audience" "TequioClient"
dotnet user-secrets set "Email:Host" "smtp.gmail.com"
dotnet user-secrets set "Email:Port" "587"
dotnet user-secrets set "Email:Username" "<TU_CORREO>"
dotnet user-secrets set "Email:Password" "<TU_APP_PASSWORD>"
dotnet user-secrets set "Email:FromAddress" "<TU_CORREO>"
dotnet user-secrets set "Email:UseStartTls" "true"
dotnet user-secrets set "Stripe:SecretKey" "sk_test_<TU_CLAVE_SANDBOX>"
```

## Ejecución Local

Desde la raíz del repositorio:

```bash
dotnet restore backend/Tequio.slnx
dotnet build backend/Tequio.slnx
dotnet run --project backend/Tequio.Api
```

Al iniciar, `DataSeeder` verifica y garantiza la existencia de la cuenta inicial de administrador maestro configurada en el sistema.

## Documentación Interactiva (Swagger)

En el entorno `Development` (o cuando `Swagger:Enabled=true`), la especificación OpenAPI y la interfaz interactiva quedan disponibles en:

- **Swagger UI:** `http://localhost:<puerto>/swagger`
- **Especificación JSON:** `http://localhost:<puerto>/swagger/v1/swagger.json`

Para probar endpoints protegidos en Swagger UI:

1. Ejecuta `POST /api/v1/auth/login` con credenciales válidas y copia el campo `token` de la respuesta.
2. Haz clic en el botón **Authorize** en la parte superior derecha.
3. Pega únicamente el token JWT (sin el prefijo `Bearer`) y confirma.