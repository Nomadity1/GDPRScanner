// Displays the privacy-policy detection result for a scan.
// Receives policy data through props; does not fetch data or perform analysis.
// Distinguishes between a detected link, no detected link, and a failed check.
// A detected policy does not confirm that its content is legally sufficient.
export default function PrivacyPolicyResult({ policy }) {
  // No result has been provided yet.
  if (!policy) {
    return <p>Privacy-policy result is not available yet.</p>;
  }

  return (
    <section className="policy-card" aria-label="Privacy policy result">
      {/* Give the result section a visible heading. */}
      <div className="policy-heading">
        <h2>Privacy policy</h2>
        <span className="policy-badge" data-state={policy.detectionStatus}>
          {{ Found: "Found", NotDetected: "Not detected", CouldNotCheck: "Could not check" }[policy.detectionStatus] ?? "Unknown status"}
        </span>
      </div>

      {/* Report that a possible policy link was identified. */}
      {policy.detectionStatus === "Found" && (
        <p>A privacy-policy link was found.</p>
      )}

      {/* The search completed, but no matching link was detected. */}
      {policy.detectionStatus === "NotDetected" && (
        <p>No privacy-policy link was detected on the scanned page.</p>
      )}

      {/* A failed check does not mean that the website has no policy. */}
      {policy.detectionStatus === "CouldNotCheck" && (
        <p>The page could not be checked for a privacy-policy link.</p>
      )}

      {/* Show the detected HTTP/HTTPS link in a new tab.
          noopener prevents the opened page from accessing this window;
          noreferrer prevents sending the referring page address. */}
      {policy.detectionStatus === "Found" &&
        /^https?:\/\//i.test(policy.policyUrl ?? "") && (
          <div className="policy-link-box">
            <a
              href={policy.policyUrl}
              target="_blank"
              rel="noopener noreferrer"
            >
              Open privacy policy<span aria-hidden="true"> ↗</span>
            </a>
            <span className="policy-link-address">{policy.policyUrl}</span>
          </div>
        )}

      {/* Keep the detected link visible while explaining the retrieval failure. */}
      {policy.detectionStatus === "Found" &&
        policy.retrievalStatus === "Failed" && (
          <p role="alert">
            {policy.errorMessage?.trim() ||
              "The privacy-policy link was found, but its content could not be retrieved."}
          </p>
        )}

      {/* Explain the limits of automated policy detection. */}
      <p>
        Finding a privacy policy does not confirm that its content is legally
        sufficient. Manual review may still be required.
      </p>
    </section>
  );
}
