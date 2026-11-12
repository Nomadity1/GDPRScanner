import "./ConsentResult.css";

// Display detection evidence only. A detected button does not mean it was clicked.
export default function ConsentResult({ consent }) {
  const labels = {
    Detected: "Detected",
    NotDetected: "Not detected",
    Failed: "Could not check",
  };

  return (
    <section className="consent-card" aria-label="Cookie consent result">
      <div className="consent-heading">
        <h2>Cookie consent</h2>
        {consent && (
          <span className="consent-badge" data-state={consent.detectionStatus}>
            {labels[consent.detectionStatus] ?? "Unknown status"}
          </span>
        )}
      </div>

      {/* Missing data, an empty search and a failed check are different outcomes. */}
      {!consent && <p>Consent result is not available for this scan.</p>}
      {consent?.detectionStatus === "Detected" && (
        <>
          <p>A cookie or consent banner was detected.</p>
          <dl className="consent-controls">
            <div>
              <dt>Accept control</dt>
              <dd>{consent.acceptControlDetected ? "Detected" : "Not detected"}</dd>
            </div>
            <div>
              <dt>Direct Reject control</dt>
              <dd>{consent.rejectControlDetected ? "Detected" : "Not detected"}</dd>
            </div>
            {typeof consent.settingsControlDetected === "boolean" && (
              <div>
                <dt>Cookie settings control</dt>
                <dd>{consent.settingsControlDetected ? "Detected" : "Not detected"}</dd>
              </div>
            )}
          </dl>
        </>
      )}
      {consent?.detectionStatus === "NotDetected" && (
        <p>No cookie or consent banner was detected on the scanned page.</p>
      )}
      {consent?.detectionStatus === "Failed" && (
        <p role="alert">
          {consent.errorMessage?.trim() || "Consent detection could not be completed."}
        </p>
      )}
      {consent && !labels[consent.detectionStatus] && (
        <p>The consent result has an unrecognized detection status.</p>
      )}
      {consent?.sourcePageUrl && (
        <p className="consent-source"><strong>Checked page:</strong> {consent.sourcePageUrl}</p>
      )}
    </section>
  );
}
