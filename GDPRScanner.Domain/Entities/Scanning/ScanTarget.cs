using System;
using System.Collections.Generic;
using System.Text;

// NB: Further development with the growth of application (see comment block below) 

namespace GDPRScanner.Domain.Entities.Scanning
{
    // Object representing a target for scanning
    public class ScanTarget
    {
        public string Url { get; init; } = string.Empty;
        // The page where scanning begins
        public Uri StartUrl { get; init; } = null!;

        // The host that the scan is allowed to explore
        public string AllowedHost { get; init; } = string.Empty;
    }
}

//ScanTarget blir användbart när ni behöver beskriva mer än bara en URL, eller samla regler för vad som är ett giltigt skanningsmål.
//Exempel för ert projekt:
//Situation Vad ScanTarget kan beskriva
//Skanna en bestämd sida	Startadressen, exempelvis https://example.com/contact.
//Skanna flera sidor på samma webbplats	Startadressen och vilken domän skanningen ska hålla sig inom.
//Skanna utvalda sidor	En lista med adresser till exempelvis startsida, kontakt och integritetspolicy.
//Ett framtida exempel skulle kunna vara:
//public class ScanTarget
//{
//    // The page where scanning begins.
//    public Uri StartUrl { get; init; } = null!;
//    // The host that the scan is allowed to explore.
//    public string AllowedHost { get; init; } = string.Empty;
//}
//Då kan objektet beskriva:
//Börja på: https://example.com/contact
//Håll skanningen inom: example.com
//Ni kan också låta ScanTarget säkerställa att adressen har ett tillåtet format och protokoll när objektet skapas. Då samlas de reglerna på ett ställe. Det ersätter inte scannerns säkerhetskontroller av exempelvis omdirigeringar.
//För er första version—en URL in och en sida skannas—är ScanTarget valfritt. Det behövs när det gör koden tydligare, inte bara för att ni använder Clean Architecture.