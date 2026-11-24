import { useId, useState } from "react";
import { useTranslation } from "react-i18next";
import NetworkRequestDetails from "./NetworkRequestDetails";
import CookieDetails from "./CookieDetails";
import MeasurementInfo from "./MeasurementInfo";
import VisitorChoiceText from "./VisitorChoiceText";

const columnLabels = [["added", "added"], ["removed", "removed"], ["remaining", "remaining"]];

export default function ObservationComparisonTable({ reject, accept, kind = "requests" }) {
  const { t } = useTranslation();
  const evidenceId = useId();
  const [selection, setSelection] = useState(null);
  const scenarios = [["Rejected", reject], ["Accepted", accept]];
  const columns = columnLabels.map(([key, label]) => [`${key}${kind === "cookies" ? "Cookies" : "Requests"}`, label]);
  function itemsFor(result, key) {
    return result?.status === "Completed" && Array.isArray(result.comparison?.[key]) ? result.comparison[key] : null;
  }
  const columnTitle = label => t(kind === "cookies" ? `comparison.cookies.column.${label}` : `comparison.column.${label}`);
  const selectedResult = scenarios.find(([scenario]) => scenario === selection?.scenario)?.[1];
  const evidence = selection ? itemsFor(selectedResult, selection.key) : null;

  return (
    <section className="tracking-observation-comparison" aria-label={t(`comparison.${kind}.title`)}>
      {kind === "cookies" ? (
        <header className="tracking-comparison-heading">
          <h4>{t("comparison.cookies.title")}</h4>
          <MeasurementInfo variant="cookieComparison" inline />
        </header>
      ) : <h3>{t("comparison.requests.title")}</h3>}
      <div className="consent-table-frame tracking-technical-table-frame">
        <table className="consent-table tracking-technical-table" aria-label={t(`comparison.${kind}.title`)}>
          <thead><tr>
            <th scope="col">{t("comparison.column.scenario")}</th>
            {columns.map(([key, label]) => <th scope="col" key={key}
              title={kind === "cookies" ? t(`comparison.cookies.explain.${label}`) : undefined}>{columnTitle(label)}</th>)}
          </tr></thead>
          <tbody>
            {scenarios.map(([scenario, result]) => (
              <tr key={scenario}>
                <th scope="row"><VisitorChoiceText text={t(`comparison.${kind}.${scenario}`)} state={scenario} /></th>
                {columns.map(([key, label]) => {
                  const items = itemsFor(result, key);
                  const selected = selection?.scenario === scenario && selection.key === key;
                  return (
                    <td key={key} className="tracking-numeric">
                      {items ? (
                        <button type="button" className="tracking-count-button"
                          aria-label={t("comparison.showEvidence", {
                            group: columnTitle(label),
                            scenario: t(`comparison.${kind}.${scenario}`), count: items.length,
                          })}
                          aria-expanded={selected} aria-controls={evidenceId}
                          onClick={() => setSelection(selected ? null : { scenario, key, label })}>
                          {items.length}
                        </button>
                      ) : <span aria-label={t("comparison.unavailable")}>–</span>}
                    </td>
                  );
                })}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <div id={evidenceId} hidden={!evidence} className="tracking-comparison-evidence">
        {evidence && <>
          <h4>{kind === "cookies" ? t(`comparison.cookies.details.${selection.label}`, {
            comparison: t(`comparison.cookies.${selection.scenario}`), count: evidence.length,
          }) : <>{t(`comparison.${kind}.${selection.scenario}`)} · {columnTitle(selection.label)} ({evidence.length})</>}</h4>
          {evidence.length === 0 ? <p>{t("comparison.empty")}</p> : (
            <ul className="network-request-list">
              {evidence.map((request, index) =>
                <li key={request.id ?? index}>{kind === "cookies" ? <CookieDetails cookie={request} /> : <NetworkRequestDetails request={request} showDomain showConsent />}</li>)}
            </ul>
          )}
        </>}
      </div>
    </section>
  );
}
