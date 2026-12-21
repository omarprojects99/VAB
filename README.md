# VAB

VAB is an ASP.NET Core MVC application for managing airline catering operations. It combines sales and offer records, catering comparisons, PNC commissions, cash-shortage tracking, redevance calculations, reporting, and role-based administration.

The primary interface is in French. Development-only demo users and demo values are fictitious and must not be interpreted as real airline data.

## Screenshots

The screenshot assets below use fictitious data only.

### Login

![Fictitious login screen](docs/screenshots/login.svg)

### Dashboard

![Fictitious agent dashboard](docs/screenshots/dashboard.svg)

## Architecture

![Architecture overview](docs/screenshots/architecture.svg)

- **Presentation:** ASP.NET Core MVC Razor views, Bootstrap, jQuery, and SignalR.
- **Application:** Controllers and extracted services for redevance, cash shortages, PDF extraction, SMS, and Agent Saisie dashboard counts.
- **Security:** ASP.NET Core Identity roles (`Admin`, `AgentSaisie`, `ResponsableCatering`, `DGF`), antiforgery validation, authentication fallback, and role checks.
- **Data:** Entity Framework Core with SQL Server and migrations.
- **External integration:** pdf.co receives uploaded PDF documents for table extraction. Twilio can be used for optional SMS delivery.

## Features

- Role-based sign-in and user administration.
- Arrival/departure sales and offer states.
- Catering comparisons and reporting.
- PNC commission calculation.
- Cash-shortage detection and application.
- Monthly redevance calculation and validation.
- PDF table extraction, with PDF validation before external upload.
- Excel export and optional SMS notifications.
- SignalR live notifications.

## Local setup

### Requirements

- .NET 8 SDK
- SQL Server, or Docker Desktop with Compose support
- Optional: pdf.co API key

### .NET with SQL Server

1. Restore and build:

   ```powershell
   dotnet restore .\VAB\VAB.sln
   dotnet build .\VAB\VAB.sln --no-restore
   ```

2. Configure the SQL Server connection:

   ```powershell
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost\SQLEXPRESS;Database=VAB;Trusted_Connection=True;TrustServerCertificate=True" --project .\VAB\VAB.csproj
   ```

3. Apply migrations:

   ```powershell
   dotnet ef database update --project .\VAB\VAB.csproj
   ```

4. Optionally configure the development administrator:

   ```powershell
   dotnet user-secrets set "AdminBootstrap:Email" "demo-admin@tunisair.example" --project .\VAB\VAB.csproj
   dotnet user-secrets set "AdminBootstrap:Password" "<strong-local-password>" --project .\VAB\VAB.csproj
   ```

5. Configure one password for each fictitious development role:

   ```powershell
   dotnet user-secrets set "DemoUsers:Admin:Password" "<strong-local-password>" --project .\VAB\VAB.csproj
   dotnet user-secrets set "DemoUsers:AgentSaisie:Password" "<strong-local-password>" --project .\VAB\VAB.csproj
   dotnet user-secrets set "DemoUsers:ResponsableCatering:Password" "<strong-local-password>" --project .\VAB\VAB.csproj
   dotnet user-secrets set "DemoUsers:DGF:Password" "<strong-local-password>" --project .\VAB\VAB.csproj
   ```

   The accounts are created only when `ASPNETCORE_ENVIRONMENT=Development`:

   | Role | Fictitious email |
   |---|---|
   | Admin | `demo.admin@tunisair.example` |
   | AgentSaisie | `demo.agent@tunisair.example` |
   | ResponsableCatering | `demo.catering@tunisair.example` |
   | DGF | `demo.dgf@tunisair.example` |

6. Configure optional integrations:

   ```powershell
   dotnet user-secrets set "PdfCo:ApiKey" "<pdf-co-api-key>" --project .\VAB\VAB.csproj
   dotnet user-secrets set "Twilio:AccountSid" "<account-sid>" --project .\VAB\VAB.csproj
   dotnet user-secrets set "Twilio:MessagingServiceSid" "<service-sid>" --project .\VAB\VAB.csproj
   dotnet user-secrets set "Twilio:AuthToken" "<auth-token>" --project .\VAB\VAB.csproj
   ```

7. Run:

   ```powershell
   dotnet run --project .\VAB\VAB.csproj
   ```

### Docker Compose

1. Copy `.env.example` to `.env` and replace every placeholder:

   ```powershell
   Copy-Item .env.example .env
   ```

2. Start SQL Server and the application:

   ```powershell
   docker compose up --build
   ```

3. Open `http://localhost:8080`. The application runs in Development mode and applies migrations automatically.

The `.env` file is not committed. Use strong, local-only passwords.

## Tests

Run the solution test project:

```powershell
dotnet test .\VAB\VAB.sln --configuration Release
```

GitHub Actions restores, builds, and tests the solution for pushes and pull requests.

## Internship contribution

This project was developed as my contribution during an internship at Tunisair. My work covered the ASP.NET Core MVC implementation, ASP.NET Core Identity role separation, EF Core/SQL Server data modeling, business workflows for sales and offers, PNC commissions and redevance calculations, SignalR notifications, PDF integration, Docker setup, documentation, and CI automation.

All data shown in demos and screenshots is fictitious and is not a representation of real Tunisair operations or personal records.

## External data notice

Uploaded PDF documents are sent to pdf.co for extraction. Do not upload documents containing real personal data unless an appropriate authorization and data-handling agreement is in place.

## Known limitations

- Some large legacy controllers are still being split; feature extraction is incremental.
- The UI is French, while technical code and documentation are in English.
- PDF extraction depends on the external pdf.co service and requires an API key.
- The OCR helper has a platform-specific path in legacy code and should be modernized before Windows-independent deployment.
- No production SMS or PDF credentials are included.
- The application does not yet have comprehensive end-to-end or browser test coverage.
- Docker Compose is intended for local development, not production deployment.
