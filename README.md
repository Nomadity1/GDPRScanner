## READ ME - GDPR SCANNER

#### GDPR SCANNER

GDPR Scanner is a digital service that offers an automated GDPR and data protection assessment of company websites. Submit your company's website URL and receive a report with recommendations to improve the GDPR compliance of your website.

#### ABOUT THE WEB APP

GDPR scanner is a web application developed as company-specific training in the .NET Software Developer Programme at [Newton Higher Vocational Education](https://www.newton.se/).

#### TECH STACK

##### Backend

- SQL Server
- C# /.NET
- ASP.NET Core Web API

##### Frontend

- JavaScript
- CSS
- React
- Vite

##### Testing

- Automated tests with Playwright

#### ARCHITECTURE

Clean architecture is applied to the solution.

GDPRScanner/
│  
│  
├── backend/  
│ │  
│ ├── GDPRScanner.Domain/  
│ ├── GDPRScanner.Application/  
│ ├── GDPRScanner.Infrastructure/ [The Scanner och the ScannerWorker are located here]
│ ├── GDPRScanner.Shared/  
│ └── GDPRScanner.Api/  
│  
├── tests/  
│ ├── GDPRScanner.Domain.Tests/  
│ ├── GDPRScanner.Application.Tests/  
│ ├── GDPRScanner.Infrastructure.Tests/  
│ └── GDPRScanner.Api.Tests/  
│  
└── frontend/  
└── gdpr-scanner-frontend/

The solution does not contain any database and no persistent storage. This means that all information from a scan only exists during the current execution and is discarded afterwards.

#### DEPENDENCIES

Dependencies through project references point inwards throughout the solution:

UI -> Application, Shared
API -> Application, Shared
Infrastructure -> Application, Domain, Shared
Application -> Domain, Shared
Domain -> No project references
Shared -> No project references

#### SCANNER BROWSER AUTOMATION

The scanner uses Microsoft.Playwright with Chromium for browser automation.

##### Install Playwright

The `GDPRScanner.Infrastructure` project references:

```powershell
    cd GDPRScanner.Infrastructure
```

```powershell
    Microsoft.Playwright
```

After restoring/building the project, install the Chromium browser:

```powershell
    dotnet build
    pwsh .\bin\Debug\net10.0\playwright.ps1 install chromium
```

##### Verify browser installation

To list installed Playwright browsers:

```powershell
    pwsh .\bin\Debug\net10.0\playwright.ps1 install --list
```
