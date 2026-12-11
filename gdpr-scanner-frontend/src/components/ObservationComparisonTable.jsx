import { Fragment, useId, useState } from "react";
import { useTranslation } from "react-i18next";
import NetworkRequestDetails from "./NetworkRequestDetails";
import CookieDetails from "./CookieDetails";
import MeasurementInfo from "./MeasurementInfo";
import VisitorChoiceText from "./VisitorChoiceText";
import { cookiesOnlyInMeasurement } from "./cookiesOnlyInMeasurement";

const columnLabels = [["added", "added"], ["removed", "removed"], ["remaining", "remaining"]];

export default function ObservationComparisonTable({ reject, accept, beforeCookies = null, kind = "requests" }) {
  const { t } = useTranslation();
  const evidenceId = useId();
  const [selection, setSelection] = useState(null);
  const scenarios = [["Rejected", reject], ["Accepted", accept]];
  const columns = columnLabels.map(([key, label]) => [`${key}${kind === "cookies" ? "Cookies" : "Requests"}`, label]);
  if (kind === "cookies") columns.push(["exclusiveCookies", "exclusive"]);
  function itemsFor(result, key, scenario) {
    if (key === "exclusiveCookies") return cookiesOnlyInMeasurement(beforeCookies, reject, accept,
      scenario);
    return result?.status === "Completed" && Array.isArray(result.comparison?.[key]) ? result.comparison[key] : null;
  }
  const exclusiveUnavailable = kind === "cookies" && scenarios.some(([scenario, result]) =>
    itemsFor(result, "exclusiveCookies", scenario) === null);
  // Rely on complete identity comparisons, never on equal snapshot counts.
  const unchangedCookies = kind === "cookies" && !exclusiveUnavailable &&
    scenarios.every(([, result]) =>
      ["addedCookies", "removedCookies", "remainingCookies"].every(key =>
        Array.isArray(result.comparison?.[key])) &&
      result.comparison.addedCookies.length === 0 &&
      result.comparison.removedCookies.length === 0);
  const columnTitle = label => t(kind === "cookies" ? `comparison.cookies.column.${label}` : `comparison.column.${label}`);
  const selectedResult = scenarios.find(([scenario]) => scenario === selection?.scenario)?.[1];
  const evidence = selection ? itemsFor(selectedResult, selection.key, selection.scenario) : null;

  function renderEvidence() {
    if (!evidence) return null;
    return <>
      <h4 id={evidenceId + "-heading"}>{kind === "cookies" ? t(`comparison.cookies.details.${selection.label}`, {
        comparison: t(selection.label === "exclusive" ? `external.phase.${selection.scenario}` : `comparison.cookies.${selection.scenario}`), count: evidence.length,
      }) : <>{t(`comparison.${kind}.${selection.scenario}`)} · {columnTitle(selection.label)} ({evidence.length})</>}</h4>
      {evidence.length === 0 ? <p>{t("comparison.empty")}</p> : (
        <ul className="network-request-list">
          {evidence.map((request, index) =>
            <li key={request.id ?? index}>{kind === "cookies"
              ? <CookieDetails cookie={request} hideConsentState />
              : <NetworkRequestDetails request={request} showDomain />}</li>)}
        </ul>
      )}
    </>;
  }

  const table = (
      <div className={`consent-table-frame tracking-technical-table-frame${kind === "cookies" ? " tracking-cookie-table-frame" : ""}`}>
        <table className={`consent-table tracking-technical-table${kind === "cookies" ? " tracking-cookie-table" : ""}`} aria-label={t(`comparison.${kind}.title`)}>
          <thead><tr>
            <th scope="col">{t("comparison.column.scenario")}</th>
            {columns.map(([key, label]) => <th scope="col" key={key}
              title={kind === "cookies" ? t(`comparison.cookies.explain.${label}`) : undefined}>{columnTitle(label)}</th>)}
          </tr></thead>
          <tbody>
            {scenarios.map(([scenario, result]) => (
              <Fragment key={scenario}>
                <tr>
                  <th scope="row"><VisitorChoiceText text={t(`comparison.${kind}.${scenario}`)} state={scenario} /></th>
                  {columns.map(([key, label]) => {
                    const items = itemsFor(result, key, scenario);
                    const selected = selection?.scenario === scenario && selection.key === key && items?.length > 0;
                    return (
                      <td key={key} className="tracking-numeric">
                        {items ? (items.length > 0 ? (
                          <button type="button" className="tracking-count-button tracking-expandable-count"
                            aria-label={t("comparison.showEvidence", {
                              group: columnTitle(label),
                              scenario: t(`comparison.${kind}.${scenario}`), count: items.length,
                            })}
                            aria-expanded={selected}
                            aria-controls={selected ? evidenceId + "-" + scenario : undefined}
                            onClick={() => setSelection(selected ? null : { scenario, key, label })}>
                            <span>{items.length}</span>
                            <span className="tracking-count-chevron" aria-hidden="true">{selected ? "▾" : "▸"}</span>
                          </button>
                        ) : <span>0</span>) : <span
                          aria-label={t(label === "exclusive" ? "comparison.cookies.exclusiveUnavailable" : "comparison.unavailable")}
                          title={label === "exclusive" ? t("comparison.cookies.exclusiveUnavailable") : undefined}
                          aria-describedby={label === "exclusive" ? evidenceId + "-missing-exclusive" : undefined}>–</span>}
                      </td>
                    );
                  })}
                </tr>
                {selection?.scenario === scenario && evidence?.length > 0 && (
                  <tr className={kind === "cookies" ? "tracking-cookie-expanded-row" : "tracking-network-expanded-row"}>
                    <td colSpan={columns.length + 1}>
                      <section id={evidenceId + "-" + scenario} className={kind === "cookies" ? "tracking-cookie-evidence" : "tracking-network-evidence"}
                        aria-labelledby={evidenceId + "-heading"}>
                        {renderEvidence()}
                      </section>
                    </td>
                  </tr>
                )}
              </Fragment>
            ))}
          </tbody>
        </table>
      </div>
  );

  return (
    <section className="tracking-observation-comparison" aria-label={t(`comparison.${kind}.title`)}>
      {kind === "cookies" ? (
        <>
          <header className="tracking-comparison-heading">
            <h4>{t("comparison.cookies.title")}</h4>
            <MeasurementInfo variant="cookieComparison" inline />
          </header>
          {unchangedCookies ? <p>{t("comparison.cookies.unchanged")}</p> : (
            <details className="tracking-cookie-comparison-disclosure">
              <summary>{t("comparison.cookies.show")}</summary>
              {table}
              {exclusiveUnavailable && (
                <p id={evidenceId + "-missing-exclusive"} className="tracking-cookie-comparison-note">
                  {t("comparison.cookies.exclusiveUnavailable")}
                </p>
              )}
            </details>
          )}
        </>
      ) : <><h3>{t("comparison.requests.title")}</h3>{table}</>}
    </section>
  );
}
