import { useId, useState } from "react";
import { useTranslation } from "react-i18next";
import NetworkObservations from "./NetworkObservations";
import VisitorChoiceText from "./VisitorChoiceText";
import { summarizeNetworkRequests } from "./summarizeNetworkRequests";

export default function NetworkMeasurements({ before, reject, accept }) {
  const { t } = useTranslation();
  const [selectedScenario, setSelectedScenario] = useState(null);
  const evidenceId = useId();
  const measurements = [
    { scenario: "BeforeConsent", requests: before, completed: Array.isArray(before) },
    { scenario: "Rejected", requests: reject?.networkRequests, completed: reject?.status === "Completed",
      result: reject, method: reject?.rejectionMethod },
    { scenario: "Accepted", requests: accept?.networkRequests, completed: accept?.status === "Completed",
      result: accept, method: accept?.acceptanceMethod },
  ].map(measurement => ({
    ...measurement,
    counts: measurement.completed && Array.isArray(measurement.requests)
      ? summarizeNetworkRequests(measurement.requests) : null,
  }));

  const selected = measurements.find(measurement => measurement.scenario === selectedScenario && measurement.counts);

  function reasonFor({ completed, scenario, result }) {
    if (completed || scenario === "BeforeConsent") return t("measurement.networkUnavailable");
    if (["ControlMissing", "SettingsUnsupported"].includes(result?.status)) {
      return t(`tracking.reason.${scenario === "Rejected" ? "reject" : "accept"}`);
    }
    return t(result?.status === "ObservationFailed" ? "measurement.observationFailed"
      : `tracking.reason.${result?.status ?? "unavailable"}`, { defaultValue: t("tracking.reason.unavailable") });
  }

  return (
    <div className="tracking-network-measurements">
      <div className="consent-table-frame tracking-technical-table-frame">
        <table className="consent-table tracking-technical-table" aria-label={t("measurement.table")}>
          <thead><tr>
            {["scenario", "requests", "domains", "externalDomains", "status", "method"].map(column =>
              <th scope="col" key={column}>{t(`measurement.column.${column}`)}</th>)}
          </tr></thead>
          <tbody>
            {measurements.map(measurement => {
              const { scenario, counts, method, result } = measurement;
              return (
                <tr key={scenario}>
                  <th scope="row"><VisitorChoiceText text={t(`external.phase.${scenario}`)} state={scenario} /></th>
                  <td className="tracking-numeric">
                    {counts ? (
                      <button type="button" className="tracking-count-button"
                        aria-label={t(`measurement.showRequests.${scenario}`, { count: counts.requestCount })}
                        title={t(`measurement.showRequests.${scenario}`, { count: counts.requestCount })}
                        aria-expanded={selected?.scenario === scenario} aria-controls={evidenceId}
                        onClick={() => setSelectedScenario(selectedScenario === scenario ? null : scenario)}>
                        {counts.requestCount}
                      </button>
                    ) : <span aria-label={t("tracking.unmeasured")}>–</span>}
                  </td>
                  {[counts?.domainCount, counts?.externalDomainCount].map((value, index) =>
                    <td key={index} className="tracking-numeric">{value ?? <span aria-label={t("tracking.unmeasured")}>–</span>}</td>)}
                  <td>
                    <span className="tracking-status">{t(counts ? "measurement.status.Completed" : "tracking.unmeasured")}</span>
                    {(!counts || result?.errorMessage?.trim()) && (
                      <details className="tracking-diagnostics">
                        <summary>{t("measurement.diagnostics")}</summary>
                        {!counts && <p>{reasonFor(measurement)}</p>}
                        {result?.errorMessage?.trim() && <p lang="en">{result.errorMessage}</p>}
                      </details>
                    )}
                  </td>
                  <td>{method && method !== "None" ? t(`measurement.choiceMethod.${method}`, {
                    defaultValue: t("measurement.method.unknown"),
                  }) : "–"}</td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
      <section id={evidenceId} hidden={!selected} className="tracking-measurement-evidence"
        aria-label={t("measurement.requestDetails")}>
        {selected && <>
          <h4>{t(`network.heading.${selected.scenario}`)}</h4>
          <NetworkObservations key={selected.scenario} observations={selected.requests} scenario={selected.scenario} listOnly />
        </>}
      </section>
    </div>
  );
}
