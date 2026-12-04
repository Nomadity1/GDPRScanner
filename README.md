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

#### SCAN TIME LIMIT

A scan has a total processing budget of 180 seconds, configured by
`Scanning:TimeoutSeconds` in `GDPRScanner.Api/appsettings.json`. This covers
website scanning (including up to ten pages for forms), consent scenarios and
privacy-policy analysis. Time spent waiting in the queue is separate.

The accepted range is 30–300 seconds. Azure can override the value with the app
setting `Scanning__TimeoutSeconds`; local PowerShell can use
`$env:Scanning__TimeoutSeconds = "240"` before starting the API. Configuration is
read when the API starts. Republish the API to apply code or packaged settings
changes to the deployed service.

Form searching has its own 30-second limit (`Scanning:FormTimeoutSeconds`, accepted
range 5–60 seconds; environment variable `Scanning__FormTimeoutSeconds`). It runs in
an isolated browser context. If this check times out or fails, its context closes
before consent testing continues. The overall report can still complete, while
the forms response reports `TimedOut` or `Failed` instead of claiming that no forms
exist. Results from an unfinished form search are not used for form assessments.
The overall processing budget still applies to the entire scan.

User cancellation remains available. After cancellation or a timeout, the worker
still allows up to 15 additional seconds for cleanup before processing the next
job. A longer budget gives slow scans more time; it does not guarantee that every
website will finish.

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

##### Publishing the API to Windows Azure App Service

Publish the API from Windows, using Visual Studio or `dotnet publish`.
The project imports `Build/PlaywrightPublish.targets`, which installs and packages
Chromium Headless Shell under `ms-playwright` and verifies the exact revision
required by the build's Playwright package. Installation failures stop publishing.
This shared target also runs in GitHub Actions; no custom target in a local
`.pubxml` profile is needed. Keep Azure account details in your local profile.

If a previous local profile contains `IncludePackagedPlaywrightBrowsers`, remove
that old target once, keeping the rest of the profile's deployment settings.
Publishing can download browser binaries and requires access to Playwright's CDN
when the required revision is not already cached. See the
[Playwright browser installation documentation](https://playwright.dev/dotnet/docs/browsers).

After pulling this change, publish the API again. Restarting Azure alone cannot
install a missing `chromium_headless_shell` executable. The frontend is published separately.

##### Verify browser installation

To list installed Playwright browsers:

```powershell
    pwsh .\bin\Debug\net10.0\playwright.ps1 install --list
```

##### Run controlled browser integration tests

From the repository root, build the test project and install Chromium once:

```powershell
dotnet build GDPRScanner.Infrastructure.Tests
powershell -ExecutionPolicy Bypass -File .\GDPRScanner.Infrastructure.Tests\bin\Debug\net10.0\playwright.ps1 install chromium
dotnet test GDPRScanner.Infrastructure.Tests --filter Category=BrowserIntegration
```

The infrastructure test project copies `xunit.runner.json` to its output directory, so both
Visual Studio Test Explorer and `dotnet test` use at most two concurrent test collections.
This prevents simultaneous Chromium sessions from exhausting local resources and causing
unrelated navigation, cancellation and cleanup checks to exceed their time limits. The
setting changes test scheduling only; it does not change scanner timeouts or skip tests.
See the [xUnit runner configuration](https://xunit.net/docs/config-xunit-runner-json#maxParallelThreads).

These tests launch real Chromium against a temporary loopback HTTP server. The
server provides Swedish/English policy links, visible and hidden text, redirects,
HTTP failures and a stalled response. No public website is required. Only the
internal test constructors allow this server's exact origin; production uses the
normal URL safety validator.

Coverage includes text extraction, navigation timeout and cancellation in both
scanner and fetcher, and the worker saving the policy outcome before publishing
Completed. Run `dotnet test` from the repository root to include these tests with
the rest of the backend suite. A missing Chromium installation causes a test
failure rather than silently skipping browser coverage.

##### Local HTTPS certificate trust

The API's http and https development launch profiles set NODE_OPTIONS=--use-system-ca.
Playwright's Node driver then uses the operating system's trusted certificate authorities
when the request guard fetches HTTPS resources. Restart the API after changing the profile.
Certificate verification remains enabled. This setting applies to local launch profiles;
deployment environments must configure their own certificate trust as needed.
See the [Node.js system CA documentation](https://nodejs.org/api/cli.html#--use-system-ca).

##### PDF privacy policies

PrivacyPolicyFetcher supports text-based PDFs served as application/pdf using PdfPig.
It also follows a single distinct policy-PDF link from an HTML landing page.
HTML with at least 500 characters and two recognized policy topics is read directly,
even when it links to supplementary PDFs. This Swedish/English retrieval heuristic
does not determine legal completeness and may miss differently worded HTML policies.
Every linked URL and redirect uses the existing URL safety checks. Extracted text
is passed to the existing PrivacyPolicyAnalyzer without format-specific changes.

Image-only PDFs require OCR, which is not supported. Unreadable PDFs and ambiguous
policy-PDF links produce a retrieval failure rather than successful empty text.
Supported documents are limited to 20 MB, 200 pages and 2 million extracted characters.
Controlled PDF fixtures cover Swedish text on multiple pages, image-only documents,
redirects, blocked destinations and the existing analysis flow.


##### Reject through cookie settings

The Reject scenario prefers a detected direct Reject control. Without one, it can
prepare a Cookiebot dialog using the known Necessary, Preferences, Statistics and
Marketing checkbox IDs. Necessary must remain checked and disabled. Optional
categories are switched off only when currently checked, then re-verified before
clicking a uniquely identified Reject or Save selection control inside the dialog.
Unknown categories, ambiguous controls and unverified selections are not saved.
Other consent providers and custom switches are currently unsupported.

The result includes rejectionMethod (None, DirectControl or SettingsFlow).
SettingsUnsupported describes a detected banner whose settings cannot be handled;
InteractionFailed describes a failed supported interaction. Only completed
measurements are compared with BeforeConsent. An unsuccessful measurement can
still preserve the method of a rejection action already performed.
