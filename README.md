## READ ME - GDPR SCANNER

#### GDPR SCANNER

GDPR Scanner is a digital service that offers an automated GDPR and data protection assessment of company websites. Submit your company's website URL and receive a report with recommendations to improve the GDPR compliance of your website.

#### ABOUT THE WEB APP

GDPR scanner is a web application developed as company-specific training in the .NET Software Developer Programme at [Newton Higher Vocational Education](https://www.newton.se/).

#### TECH STACK

##### Backend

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
│ ├── GDPRScanner.Application.Tests/  
│ ├── GDPRScanner.Infrastructure.Tests/  
│ └── GDPRScanner.Api.Tests/  
│  
└── frontend/  
└── gdpr-scanner-frontend/

The solution does not contain any database and no persistent storage. This means that all information from a scan only exists during the current execution and is discarded afterwards.

#### DEPENDENCIES

Dependencies through project references point inwards throughout the solution:

UI -> No project references
API -> Application, Infrastructure, Shared
Infrastructure -> Application, Domain
Application -> Domain, Shared
Domain -> Shared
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

##### Accept through cookie consent

The Accept scenario detects and executes a supported consent acceptance control. It records the acceptance method and captures cookies and network requests observed after the interaction. The collected observations are compared with the initial BeforeConsent baseline. Only completed measurements are used for comparison. An unsuccessful measurement does not produce a completed comparison result. The scenario records technical observations associated with accepting consent. It does not determine whether the observed cookies or requests are legally justified.

##### Consent comparison

The Consent Comparison scenario combines the completed Accept and Reject measurements with the BeforeConsent baseline to identify changes in cookies and network requests across consent states. The comparison uses cookie identity based on cookie name, normalized domain and path. Network requests are compared using their full URL and resource type. The analysis identifies cookies and requests added or observed after acceptance, as well as cookies and requests that remain after rejection. Comparisons are produced only when the corresponding scenario has completed successfully. The resulting observations are evaluated by consent analysis rules and may generate findings such as Observed, PotentialIssue or ManualReviewRequired. These findings describe technical behaviour and do not, by themselves, establish legal non-compliance.

##### Form scanning

Form scanning uses Playwright to inspect rendered pages and detect HTML forms and their input fields. It collects available form information, including action URL and HTTP method, together with field attributes such as name, ID, type, label, placeholder, autocomplete and required status. Detected fields are classified into supported categories: Name, Email, Phone, Address, FreeText or Unknown. Classification is based on available field attributes and textual indicators. Fields that cannot be classified reliably remain Unknown. The scanner can inspect forms across multiple pages within the same website, subject to configured page and scanning limits. It records observations without submitting forms or transmitting user-provided data. The collected observations are evaluated by form analysis rules. These can identify detected forms, forms without identified privacy information and cases where the association with privacy information is unclear. Findings may require manual review.

##### Privacy policy scanning

Privacy policy scanning identifies links to privacy policies and retrieves readable policy content from HTML pages or supported PDF documents. For HTML pages, the scanner extracts visible text and text contained in collapsed sections that are present in the page's DOM. It also records policy metadata, including the final URL, page title and retrieval time. The PrivacyPolicyAnalyzer examines the retrieved text using predefined patterns for the following categories:

- Date or version  
- Data subject rights  
- Legal bases  
- Retention periods  
- Third parties and recipients  
- International transfers  
- Cookies, analytics and advertising   
- Contact information and data protection officers   

When relevant text is identified, the analyzer stores the matching text as evidence together with its position in the retrieved content. Each category receives an analysis status indicating whether information was found, not found or requires manual review. The analysis identifies relevant information in the retrieved text. It does not assess whether the information is complete, accurate or legally sufficient. A missing match does not establish that the information is absent from the website or that the organisation is non-compliant.  
