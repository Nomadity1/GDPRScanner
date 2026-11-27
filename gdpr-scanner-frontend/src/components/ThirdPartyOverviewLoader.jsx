import { useEffect, useState } from "react";
import { getThirdPartyServices } from "../api/scanApi";
import ExternalConnections from "./ExternalConnections";
import ThirdPartyOverview from "./ThirdPartyOverview";

// A missing or malformed result must not be presented as zero external domains.
function isSavedSummary(result) {
  if (result?.observations === null) return true;
  return Array.isArray(result?.observations) &&
    Number.isInteger(result.thirdPartyDomainCount) && result.thirdPartyDomainCount >= 0 &&
    Number.isInteger(result.knownServiceCount) && result.knownServiceCount >= 0 &&
    result.observations.every(item => item && typeof item.id === "string" &&
      typeof item.domain === "string" && item.domain.trim().length > 0 &&
      typeof item.consentState === "string" &&
      Number.isInteger(item.observationCount) && item.observationCount > 0 &&
      Number.isInteger(item.requestCount) && item.requestCount >= 0 &&
      (item.serviceName === null || typeof item.serviceName === "string" && item.serviceName.trim().length > 0) &&
      (item.serviceCategory === null || typeof item.serviceCategory === "string" && item.serviceCategory.trim().length > 0));
}

export default function ThirdPartyOverviewLoader({ scanId, requestsByState, children }) {
  const [snapshot, setSnapshot] = useState(null);

  useEffect(() => {
    if (!scanId) return;
    const controller = new AbortController();
    let active = true;
    async function load() {
      try {
        const result = await getThirdPartyServices(scanId, controller.signal);
        if (!isSavedSummary(result)) throw new Error("Could not load the third-party summary.");
        if (active) setSnapshot({ scanId, result, error: null });
      } catch (error) {
        if (!active || controller.signal.aborted) return;
        setSnapshot({ scanId, result: null,
          error: error instanceof Error ? error.message : "Could not load the third-party summary." });
      }
    }
    void load();
    return () => {
      active = false;
      controller.abort();
    };
  }, [scanId]);

  if (!scanId) return null;
  const current = snapshot?.scanId === scanId ? snapshot : null;
  if (requestsByState) {
    return <ExternalConnections result={current?.result} requestsByState={requestsByState} loading={!current}>{children}</ExternalConnections>;
  }
  if (!current || current.error) {
    return (
      <section className="result-group third-party-overview" aria-label="Third-party overview">
        <header className="result-group-heading"><h2>Third-party overview</h2></header>
        <p role={current?.error ? "alert" : "status"}>{current?.error || "Loading third-party summary..."}</p>
      </section>
    );
  }
  return <ThirdPartyOverview result={current.result} />;
}
