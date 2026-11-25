import { Fragment, useId, useState } from "react";
import { useTranslation } from "react-i18next";
import CookieDetails from "./CookieDetails";
import VisitorChoiceText from "./VisitorChoiceText";

function groupCookies(cookies) {
  const groups = { choice: [], tracking: [], review: [] };
  for (const cookie of cookies) {
    const assessment = cookie.assessment;
    const group = assessment?.kind === "savesChoice" ? "choice"
      : ["analytics", "marketing"].includes(assessment?.purpose) ? "tracking" : "review";
    groups[group].push(cookie);
  }
  return groups;
}

export default function CookieMeasurements({ cookies = {}, reject, accept, snapshotCount }) {
  const { t } = useTranslation();
  const [selection, setSelection] = useState(null);
  const evidenceId = useId();
  const rows = [
    { key: "before", result: null, observations: cookies.before },
    { key: "reject", result: reject, observations: reject?.status === "Completed" ? cookies.reject : null },
    { key: "accept", result: accept, observations: accept?.status === "Completed" ? cookies.accept : null },
  ].map(row => {
    const observations = Array.isArray(row.observations) ? row.observations : null;
    const measuredWithoutChoice = row.key === "before" && snapshotCount > 1 && observations !== null;
    const added = row.key !== "before" && observations && Array.isArray(row.result?.comparison?.addedCookies)
      ? row.result.comparison.addedCookies : null;
    const addedIds = new Set((added ?? []).map(cookie => cookie.id).filter(Boolean));
    return {
      ...row, observations, added, addedIds, measuredWithoutChoice,
      groups: groupCookies(observations ?? []),
      label: t(`external.phase.${{ before: "BeforeConsent", reject: "Rejected", accept: "Accepted" }[row.key]}`),
    };
  });
  const selected = rows.find(row => row.key === selection?.row && row.groups[selection?.group]?.length > 0);
  const ordered = selected ? [...selected.groups[selection.group]].sort((left, right) =>
    Number(selected.addedIds.has(right.id)) - Number(selected.addedIds.has(left.id))) : [];

  function unavailableReason(row) {
    const status = row.result?.status;
    const reason = ["ControlMissing", "SettingsUnsupported"].includes(status)
      ? `tracking.reason.${row.key}` : `tracking.reason.${status ?? "unavailable"}`;
    return t(reason, { defaultValue: t("tracking.reason.unavailable") });
  }

  return (
    <>
      <div className="consent-table-frame tracking-technical-table-frame tracking-cookie-table-frame">
        <table className="consent-table tracking-measurements tracking-cookie-table" aria-label={t("tracking.table")}>
          <thead><tr>
            <th scope="col">{t("measurement.column.scenario")}</th>
            <th scope="col">{t("cookies.column.total")}</th>
            <th scope="col">{t("cookies.column.summary")}</th>
          </tr></thead>
          <tbody>
            {rows.map(row => (
              <Fragment key={row.key}>
              <tr>
                <th scope="row"><VisitorChoiceText text={row.label} state={{ reject: "Rejected", accept: "Accepted" }[row.key]} /></th>
                <td className="tracking-numeric">
                  {row.observations ? row.observations.length : <span aria-label={t("tracking.unmeasured")}>–</span>}
                </td>
                <td>
                  {row.observations ? (
                    <div className="tracking-cookie-assessment">
                      {row.observations.length === 0 ? t("cookies.noneObserved")
                        : Object.entries(row.groups).filter(([, items]) => items.length > 0).map(([group, items]) => {
                          const active = selected?.key === row.key && selection?.group === group;
                          const label = t(`cookies.groupLabel.${group}`, { count: items.length });
                          const action = t("cookies.showGroup", {
                            group: t(`cookies.groupTitle.${group}`, { count: items.length }), scenario: row.label,
                          });
                          return (
                            <div className="tracking-cookie-summary-row" key={group}>
                              <button type="button" className="tracking-cookie-group-button"
                                aria-label={action} title={action} aria-expanded={active} aria-controls={active ? evidenceId + "-" + row.key : undefined}
                                onClick={() => setSelection(active ? null : { row: row.key, group })}>
                                <strong>{items.length}</strong>{" "}<span>{label}</span><span className="tracking-cookie-group-chevron" aria-hidden="true">{active ? "▾" : "▸"}</span>
                              </button>
                            </div>
                          );
                        })}
                      {Array.isArray(cookies.before) && cookies.before.length > 0 && row.added?.length > 0 &&
                        <p className="tracking-cookie-comparison-note">{t("cookies.newCompared", { count: row.added.length })}</p>}
                    </div>
                  ) : <>
                    <strong>{t("tracking.unmeasured")}</strong>
                    <span className="tracking-measurement-reason">{unavailableReason(row)}</span>
                  </>}
                  {row.measuredWithoutChoice && (
                    <details className="tracking-cookie-method">
                      <summary>{t("cookies.measurementInfo")}</summary>
                      <p>{t("tracking.noChoiceSnapshots", { count: snapshotCount - 1 })}</p>
                    </details>
                  )}
                </td>
              </tr>
              {selected?.key === row.key && (
                <tr className="tracking-cookie-expanded-row">
                  <td colSpan={3}>
                    <section className="tracking-cookie-evidence" id={evidenceId + "-" + row.key}
                      aria-label={t("cookies.selectedList")}>
                      <h4>{t(`cookies.groupTitle.${selection.group}`, { count: ordered.length })}</h4>
                      <p className="tracking-cookie-context">{selected.label}</p>
                      <ul>{ordered.map((cookie, index) =>
                        <li key={cookie.id ?? index}>
                          <CookieDetails cookie={cookie} hideAssessmentBadge={selection.group === "choice" ||
                            (selection.group === "tracking" && cookie.assessment?.kind === "observed")} />
                        </li>)}</ul>
                    </section>
                  </td>
                </tr>
              )}
              </Fragment>
            ))}
          </tbody>
        </table>
      </div>
    </>
  );
}
