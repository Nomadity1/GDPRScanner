import { Fragment, useId, useState } from "react";
import { useTranslation } from "react-i18next";
import NetworkObservations from "./NetworkObservations";
import VisitorChoiceText from "./VisitorChoiceText";
import { summarizeNetworkRequests } from "./summarizeNetworkRequests";

export default function NetworkMeasurements({ before, reject, accept }) {
  const { t } = useTranslation();
  const [selection, setSelection] = useState(null);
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

  const selected = measurements.find(measurement => measurement.scenario === selection?.scenario && measurement.counts);
  const externalOnly = selection?.view === "external";
  const selectedRequests = selected ? (externalOnly
    ? selected.requests.filter(request => request.domain && request.partyType === "ThirdParty")
    : selected.requests) : [];

  function countButton(count, scenario, view) {
    if (count == null) return <span aria-label={t("tracking.unmeasured")}>–</span>;
    if (count === 0) return <span>0</span>;
    const expanded = selected?.scenario === scenario && selection.view === view;
    const label = t(`measurement.${view === "external" ? "showExternalDomains" : "showRequests"}.${scenario}`, { count });
    return (
      <button type="button" className="tracking-count-button tracking-expandable-count"
        aria-label={label} title={label} aria-expanded={expanded}
        aria-controls={expanded ? evidenceId + "-" + scenario : undefined}
        onClick={() => setSelection(expanded ? null : { scenario, view })}>
        <span>{count}</span>
        <span className="tracking-count-chevron" aria-hidden="true">{expanded ? "▾" : "▸"}</span>
      </button>
    );
  }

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
                <Fragment key={scenario}>
                  <tr>
                    <th scope="row"><VisitorChoiceText text={t(`external.phase.${scenario}`)} state={scenario} /></th>
                    <td className="tracking-numeric">
                      {countButton(counts?.requestCount, scenario, "all")}
                    </td>
                    <td className="tracking-numeric">{counts?.domainCount ?? <span aria-label={t("tracking.unmeasured")}>–</span>}</td>
                    <td className="tracking-numeric">{countButton(counts?.externalDomainCount, scenario, "external")}</td>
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
                  {selected?.scenario === scenario && selectedRequests.length > 0 && (
                    <tr className="tracking-network-expanded-row">
                      <td colSpan={6}>
                        <section id={evidenceId + "-" + scenario} className="tracking-network-evidence"
                          aria-label={t(externalOnly ? "measurement.externalDetails" : "measurement.requestDetails")}>
                          <h4>{externalOnly ? t("measurement.externalHeading", { measurement: t(`external.phase.${scenario}`) })
                            : t(`network.heading.${scenario}`)}</h4>
                          <NetworkObservations key={scenario + "-" + selection.view} observations={selectedRequests} scenario={scenario} listOnly />
                        </section>
                      </td>
                    </tr>
                  )}
                </Fragment>
              );
            })}
          </tbody>
        </table>
      </div>
    </div>
  );
}
