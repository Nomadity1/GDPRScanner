// Page component for initiating and displaying GDPR scans
// - handles user interactions for starting a scan
// - keeps track of the UI scan state: frontend scanId and error

import { useState } from "react";
import ScanForm from "../components/ScanForm";
import { startScan } from "../api/scanApi";
import "./ScanPage.css";
import ScanStatus from "../components/ScanStatus";
import PrivacyPolicyResultLoader from "../components/PrivacyPolicyResultLoader";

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
          <h1>Welcome to the GDPR Scanner</h1>
          <p className="scan-page-intro">Test website GDPR compliance.</p>
          <p className="scan-page-intro">
            Identify potential GDPR issues on your website.
          </p>
          <p className="scan-page-intro">
            Enter the website address and start the scan.
          </p>
          <div className="scan-page-main__scan-pageform">
            {/* Scan form component */}
            <ScanForm
              url={url}
              setUrl={setUrl}
              onStartScan={handleStartScan}
              isStarting={isStarting}
            />
            {error && <p>{error}</p>}

            {scanId && (
              <div>
                <p>Scan started.</p>
                <p>Scan ID: {scanId}</p>
              </div>
            )}
          </div>

          {/* Display live status and load the result after scan completion. */}
          {scanId && (
            <ScanStatus scanId={scanId}>
              <PrivacyPolicyResultLoader scanId={scanId} />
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
            No data will be saved between scans.
          </p>
        </div>
      </section>
    </>
  );
}
