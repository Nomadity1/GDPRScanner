import { useEffect, useState } from "react";
import { getAcceptResult, getConsentComparisonFindings, getRejectResult } from "../api/scanApi";

export default function ConsentFindings({ scanId }) {
  const [snapshot, setSnapshot] = useState(null);

  useEffect(() => {
    if (!scanId) return;

    const controller = new AbortController();
    let isActive = true;

    async function loadFindings() {
      try {
        // Findings alone cannot tell us which comparisons were possible.
        // Load the saved scenario outcomes too, without repeating any browser interaction.
        const [findingsResponse, rejectResponse, acceptResponse] = await Promise.allSettled([
          getConsentComparisonFindings(scanId, controller.signal),
          getRejectResult(scanId, controller.signal),
          getAcceptResult(scanId, controller.signal),
        ]);
        if (findingsResponse.status === "rejected") throw findingsResponse.reason;
        const findings = findingsResponse.value;
        if (!Array.isArray(findings)) {
          throw new Error("Could not load consent findings.");
        }
        if (isActive) setSnapshot({
          scanId,
          findings,
          reject: rejectResponse.value?.reject,
          accept: acceptResponse.value?.accept,
          scenarioLoadFailed: rejectResponse.status === "rejected" || acceptResponse.status === "rejected",
          error: null,
        });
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

  const { reject, accept } = current;
  const rejectCompared = reject?.status === "Completed" && reject.comparison != null;
  const acceptCompared = accept?.status === "Completed" && accept.comparison != null;
  const limited = current.scenarioLoadFailed || !rejectCompared || !acceptCompared;
  const addedCookies = acceptCompared && Array.isArray(accept.comparison.addedCookies)
    ? accept.comparison.addedCookies.length : null;

  return (
    <section>
      <h2>Consent analysis</h2>

      {limited && (
        <div>
          <h3>Limited consent analysis</h3>
          {current.scenarioLoadFailed && <p>Some scenario results could not be loaded. Analysis coverage could not be fully determined.</p>}
          {!rejectCompared && (
            <p>{reject?.status === "Completed"
              ? "The Reject measurement completed, but its comparison with Before consent is unavailable."
              : !reject ? "The Reject result is unavailable. Comparisons involving Reject could not be assessed."
              : "The rejection step was not completed. Comparisons involving Reject are unavailable."}</p>
          )}
          {!acceptCompared && (
            <p>{accept?.status === "Completed"
              ? "The Accept measurement completed, but its comparison with Before consent is unavailable."
              : !accept ? "The Accept result is unavailable. Comparisons involving Accept could not be assessed."
              : "The acceptance step was not completed. Comparisons involving Accept are unavailable."}</p>
          )}
        </div>
      )}

      {addedCookies !== null && addedCookies > 0 && (
        <p>{addedCookies} {addedCookies === 1 ? "cookie was" : "cookies were"} added after acceptance compared with Before consent.
          {" "}Their purposes and whether they require consent need manual review.</p>
      )}

      {consentFindings.length === 0 && (
        <p>{limited
          ? "No consent-related findings are available from the rules that could be evaluated. Some rules require comparisons that were unavailable."
          : "No consent-related findings were returned for the completed comparisons. This does not confirm that the website meets consent requirements."}</p>
      )}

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
