### READ ME - GDPR SCANNER

##### GDPR SCANNER

GDPR Scanner is a digital service that offers an automated GDPR and data protection assessment of company websites. Submit your company's website URL and receive a report with recommendations to improve the GDPR compliance of your website.

##### ABOUT THE WEB APP

GDPR scanner is a web application developed as company-specific training in the .NET Software Developer Programme at [Newton Higher Vocational Education](https://www.newton.se/).

##### TECH STACK

###### Backend

- SQL Server
- C# /.NET
- ASP.NET Core Web API

###### Frontend

- JavaScript
- CSS
- React
- Vite

###### Testing

- Automated tests with Playwright

##### ARCHITECTURE

Clean architecture

GDPRScanner/
│  
│  
├── backend/  
│ │  
│ ├── GDPRScanner.Domain/  
│ ├── GDPRScanner.Application/  
│ ├── GDPRScanner.Infrastructure/  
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
  
- Scanner uses browser automation with Playwright  
- No database, no EF Core, no persistent storage – all information from a scan exists only during the current execution and is discarded afterwards.  
  
##### DEPENDENCIES  
  
Dependencies through project references point inwards throughout the solution:  
  
UI -> Application, Shared  
API -> Application, Shared  
Infrastructure -> Application, Domain, Shared  
Application -> Domain, Shared  
Domain -> No project references  
Shared -> No project references  
