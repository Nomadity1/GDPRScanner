// Page component for initiating and displaying GDPR scans
// - handles user interactions for starting a scan
// - keeps track of the UI scan state: frontend scanId and error

import { useState } from "react";
import ScanForm from "../components/ScanForm";
import { startScan } from "../api/scanApi";
import "./ScanPage.css";
import "../components/ResultGroups.css";
import ScanStatus from "../components/ScanStatus";
import PrivacyPolicyResultLoader from "../components/PrivacyPolicyResultLoader";
import CookieInformationOverview from "../components/CookieInformationOverview";
import RejectResultLoader from "../components/RejectResultLoader";
import ConsentResultLoader from "../components/ConsentResultLoader";
import ObservationResultsLoader from "../components/ObservationResultsLoader";
import AcceptResultLoader from "../components/AcceptResultLoader";
import ConsentFindings from "../components/ConsentFindings";
import ThirdPartyOverviewLoader from "../components/ThirdPartyOverviewLoader";

export default function ScanPage() {
  const [url, setUrl] = useState("");
  const [isStarting, setIsStarting] = useState(false);
  const [scanId, setScanId] = useState(null);
  const [error, setError] = useState(null);

  // Helper function to validate URLs
  // Function for URL validation
  function isValidUrl(value) {
    try {
      const url = new URL(value);

      return url.protocol === "http:" || url.protocol === "https:";
    } catch {
      return false;
    }
  }

  async function handleStartScan() {
    setError(null);
    setScanId(null);

    // Validate the URL before starting the scan
    if (!isValidUrl(url)) {
      setError("Please enter a valid HTTP or HTTPS URL.");
      return;
    }

    // Start the scan process
    setIsStarting(true);

    // Error handling for starting the scan
    try {
      const result = await startScan(url);

      setScanId(result.scanId);
    } catch (error) {
      setError(error.message);
    } finally {
      setIsStarting(false);
    }
  }

  // User-visible scan information and error messages
  return (
    <>
      <section className="scan-page-main">
        <div className="scan-page-content">
          <h1>GDPR Scanner</h1>
          <p className="scan-page-intro">
            Find privacy information on your website and see what needs a closer
            look.
          </p>
          <div className="scan-page-main__scan-pageform">
            <label htmlFor="website-url">Website address</label>
            <ScanForm
              url={url}
              setUrl={setUrl}
              onStartScan={handleStartScan}
              isStarting={isStarting}
            />
            {error && <p>{error}</p>}

            {scanId && (
              <div className="scan-reference">
                <p>Scan started.</p>
                <p>Scan ID: {scanId}</p>
              </div>
            )}
          </div>

          {/* Display live status and load the result after scan completion. */}
          {scanId && (
            <ScanStatus key={scanId} scanId={scanId}>
              <PrivacyPolicyResultLoader scanId={scanId} />
              <CookieInformationOverview scanId={scanId} />
              {/* Group the consent measurements, findings and external services together. */}
              <section
                className="result-group"
                aria-label="Tracking overview"
              >
                <header className="result-group-heading">
                  <h2>Tracking overview</h2>
                  <p>See which cookies, requests and external services were observed in each consent scenario.</p>
                </header>
                <ConsentResultLoader scanId={scanId} />
                <div className="result-phase">
                  <h3>Before consent</h3>
                  <ObservationResultsLoader scanId={scanId} kind="cookies" />
                  <ObservationResultsLoader scanId={scanId} kind="network" />
                </div>
                <RejectResultLoader scanId={scanId} />
                <AcceptResultLoader scanId={scanId} />
                <ConsentFindings scanId={scanId} />
                <ThirdPartyOverviewLoader scanId={scanId} />
              </section>
            </ScanStatus>
          )}

          <p className="scan-page-assist">
            Ensure your website is publicly accessible for the scan to work
            correctly.
          </p>
          <p className="scan-page-assist">
            This tool provides a preliminary assessment and may not cover all
            aspects of GDPR compliance.
          </p>
          <p className="scan-page-assist">
            Results are stored temporarily while the server is running.
          </p>
        </div>
      </section>
    </>
  );
}
