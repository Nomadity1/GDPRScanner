using GDPRScanner.Domain.Entities.Consent;

namespace GDPRScanner.Application.Models.Consent;

//This is a package that contains the result of a consent scan.
//It is used to store the observation made during the scan, as well as the selectors for the accept and reject controls on the page.
//The selectors are used for further analysis and testing.
// Selector is a search pattern that can be used by Playwright to find an element on the page.
public sealed class ConsentScanResult
{
    public required ConsentObservation Observation { get; init; } // What was found and can be used for further analysis.

    public string? AcceptSelector { get; init; } //Describes how Infrastructure can find the accept control on the page. It is used for further analysis and testing.

    public string? RejectSelector { get; init; }  //Describes how Infrastructure can find the reject control on the page. It is used for further analysis and testing.
    public string? PreferencesBannerSelector { get; init; }
    
    }