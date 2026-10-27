import { useEffect, useState } from "react";
import { getConsentComparisonFindings } from "../api/scanApi";

export default function ConsentFindings({ scanId }) {
  const [snapshot, setSnapshot] = useState(null);

  useEffect(() => {
    if (!scanId) return;

    const controller = new AbortController();
    let isActive = true;

    async function loadFindings() {
      try {
        const findings = await getConsentComparisonFindings(
          scanId,
          controller.signal,
        );
        if (!Array.isArray(findings)) {
          throw new Error("Could not load consent findings.");
        }
        if (isActive) setSnapshot({ scanId, findings, error: null });
      } catch (error) {
        if (!isActive || controller.signal.aborted) return;
        setSnapshot({
          scanId,
          findings: null,
          error:
            error instanceof Error
              ? error.message
              : "Could not load consent findings.",
        });
      }
    }

    void loadFindings();
    return () => {
      isActive = false;
      controller.abort();
    };
  }, [scanId]);

  if (!scanId) return null;

  const current = snapshot?.scanId === scanId ? snapshot : null;
  if (!current || current.error) {
    return (
      <section>
        <h2>Consent analysis</h2>
        <p role={current?.error ? "alert" : "status"}>
          {current?.error || "Loading consent findings..."}
        </p>
      </section>
    );
  }

  const consentFindings = current.findings.filter(
    (finding) =>
      typeof finding.ruleId === "string" &&
      finding.ruleId.startsWith("CONSENT-"),
  );

  if (consentFindings.length === 0) {
    return (
      <section>
        <h2>Consent analysis</h2>
        <p>No consent-related findings were returned.</p>
      </section>
    );
  }

  return (
    <section>
      <h2>Consent analysis</h2>

      {consentFindings.map((finding) => (
        <article
          key={finding.ruleId + finding.supportingObservationIds.join("-")}
        >
          <h3>{finding.title}</h3>
          <p>{finding.description}</p>
          <p>Type: {finding.type}</p>

          {finding.supportingObservationIds.length > 0 && (
            <details>
              <summary>Supporting observations</summary>
              <ul>
                {finding.supportingObservationIds.map((id) => (
                  <li key={id}>{id}</li>
                ))}
              </ul>
            </details>
          )}
        </article>
      ))}
    </section>
  );
}
