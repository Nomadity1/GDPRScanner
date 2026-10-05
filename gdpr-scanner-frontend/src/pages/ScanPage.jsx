// Page component for initiating and displaying GDPR scans
// - handles user interactions for starting a scan
// - keeps track of the UI scan state: frontend scanId, status, and error

import { useState } from "react";
import ScanForm from "../components/ScanForm";
import { startScan } from "../api/scanApi";
import "./ScanPage.css";

export default function ScanPage() {
  const [url, setUrl] = useState("");
  const [isStarting, setIsStarting] = useState(false);
  const [scanId, setScanId] = useState(null);
  const [status, setStatus] = useState(null);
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
    setStatus(null);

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
      setStatus(result.status);
    } catch (error) {
      setError(error.message);
    } finally {
      setIsStarting(false);
    }
  }

  // User-visible scan information and error messages
  return (
    <div>
      <h1>GDPR Scanner</h1>

      {/* Scan form for user input */}
      <ScanForm
        url={url}
        setUrl={setUrl}
        onStartScan={handleStartScan}
        isStarting={isStarting}
      />

      {/* Error messages */}
      {error && <p>{error}</p>}

      {/* Scan messages */}
      {scanId && (
        <div>
          <p>Scan started.</p>
          <p>Scan ID: {scanId}</p>
          <p>Status: {status}</p>
        </div>
      )}
    </div>
  );
}
