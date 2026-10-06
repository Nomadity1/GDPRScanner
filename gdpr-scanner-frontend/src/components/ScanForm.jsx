// Form component for initiating a GDPR scan
// - handles user input for the URL
// - triggers the scan start process
// - shows a loading state while the scan is starting
// - Takes parameters from parent component (StartPage)

import "./ScanForm.css";

export default function ScanForm({ url, setUrl, onStartScan, isStarting }) {
  return (
    <>
      <div className="scan-form">
        {/* Input for the URL to be scanned */}
        <input
          className="scan-form__url-input"
          id="website-url"
          name="websiteUrl"
          type="url"
          value={url}
          onChange={(event) => setUrl(event.target.value)}
          placeholder="https://example.com"
        />

        {/* Button for starting the scan, disabled until form is filled */}
        <button
          className="scan-form__start-button"
          onClick={onStartScan}
          disabled={isStarting}
        >
          {isStarting ? "Starting..." : "Start scan"}
        </button>
      </div>
    </>
  );
}
