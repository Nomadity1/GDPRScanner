import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import { getAcceptResult, getCookieObservations, getNetworkObservations, getRejectResult } from "../api/scanApi";
import AcceptResult from "./AcceptResult";
import ConsentFindings from "./ConsentFindings";
import ConsentResultLoader from "./ConsentResultLoader";
import CookieInformationOverview from "./CookieInformationOverview";
import CookieDetails from "./CookieDetails";
import NetworkObservations from "./NetworkObservations";
import RejectResult from "./RejectResult";
import ThirdPartyOverviewLoader from "./ThirdPartyOverviewLoader";
import { countNetworkRequests } from "./countNetworkRequests";
import "./ConsentResult.css";
import "./TrackingOverview.css";

function cookieList(value) {
  return Array.isArray(value) ? value : null;
}

function unavailableReason(scenario, status) {
  if (status === "ControlMissing" || status === "SettingsUnsupported") {
    return `tracking.reason.${scenario}`;
  }
  return `tracking.reason.${status ?? "unavailable"}`;
}

function CookieMeasurements({ cookies, reject, accept, snapshotCount }) {
  const { t } = useTranslation();
  const bothUnavailable = ["ControlMissing", "SettingsUnsupported"].includes(reject?.status) &&
    accept?.status === "ControlMissing";
  const rows = bothUnavailable ? ["before", "both"] : ["before", "reject", "accept"];

  return (
    <section aria-label={t("tracking.cookies")}>
      <h3>{t("tracking.cookies")}</h3>
      <div className="consent-table-frame">
        <table className="consent-table tracking-measurements" aria-label={t("tracking.table")}>
          <thead><tr><th scope="col">{t("tracking.choice")}</th><th scope="col">{t("tracking.observed")}</th></tr></thead>
          <tbody>
            {rows.map(key => {
              const observations = cookies[key];
              const measuredWithoutChoice = key === "before" && snapshotCount > 1 && observations !== null;
              const label = t(measuredWithoutChoice ? "tracking.withoutChoice" : `tracking.${key}`);
              const scenario = key === "reject" ? reject : key === "accept" ? accept : null;
              // The comparison references the same observations as the measured scenario.
              const addedIds = new Set(cookieList(scenario?.comparison?.addedCookies)?.map(cookie => cookie.id));
              const ordered = addedIds.size > 0 && observations
                ? [...observations].sort((left, right) => Number(addedIds.has(right.id)) - Number(addedIds.has(left.id)))
                : observations;
              const reason = key === "both" ? "tracking.reason.both" : unavailableReason(key, scenario?.status);
              return (
                <tr key={key}>
                  <th scope="row">{label}</th>
                  <td>
                    {observations?.length > 0 ? (
                      <details className="tracking-cookie-count">
                        <summary aria-label={t("tracking.cookieToggle", {
                          countLabel: t("tracking.cookieCount", { count: observations.length }),
                          scenario: label,
                        })}>{observations.length}</summary>
                        <ul>
                          {ordered.map(cookie => (
                            <li key={cookie.id}>
                              <CookieDetails cookie={cookie} addedSinceBefore={addedIds.has(cookie.id)} />
                            </li>
                          ))}
                        </ul>
                      </details>
                    ) : observations ? 0 : (
                      <>
                        <strong>{t("tracking.unmeasured")}</strong>
                        <span className="tracking-measurement-reason">
                          {t(key === "before" ? "tracking.reason.unavailable" : reason, {
                            defaultValue: t("tracking.reason.unavailable"),
                          })}
                        </span>
                      </>
                    )}
                    {measuredWithoutChoice && <NoChoiceMeasurement cookies={observations} snapshotCount={snapshotCount} />}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </section>
  );
}

function NoChoiceMeasurement({ cookies, snapshotCount }) {
  const { t } = useTranslation();
  const purposes = { analytics: 0, marketing: 0, security: 0, consentManagement: 0, unknown: 0 };
  for (const { assessment } of cookies) {
    const purpose = assessment?.purpose;
    purposes[Object.hasOwn(purposes, purpose) ? purpose : "unknown"]++;
  }
  const observedPurposes = Object.entries(purposes).filter(([, count]) => count > 0);

  return (
    <div className="tracking-no-choice">
      <p>{t("tracking.noChoiceSnapshots", { count: snapshotCount - 1 })}</p>
      {observedPurposes.length > 0 && (
        <ul aria-label={t("tracking.noChoicePurposes")}>
          {observedPurposes.map(([purpose, count]) => (
            <li key={purpose}>{t(`tracking.noChoicePurpose.${purpose}`, { count })}</li>
          ))}
        </ul>
      )}
    </div>
  );
}

function CookieReview({ cookies, reject, accept }) {
  const { t } = useTranslation();
  const addedAfterReject = cookieList(reject?.comparison?.addedCookies)?.length;
  const addedAfterAccept = cookieList(accept?.comparison?.addedCookies)?.length;
  const counts = { savesChoice: 0, trackingReview: 0, functionalReview: 0, possibleIssue: 0, manualReview: 0, unavailableReview: 0 };
  for (const { assessment } of cookies.reject ?? []) {
    const kind = assessment?.kind;
    if (["analytics", "marketing"].includes(assessment?.purpose)) counts.trackingReview++;
    else if (kind === "manualReview" && assessment.catalogHint?.category === "Functional") counts.functionalReview++;
    else if (Object.hasOwn(counts, kind)) counts[kind]++;
    else counts.unavailableReview++;
  }
  const reviewItems = Object.entries(counts).filter(([, count]) => count > 0);
  const trackingRequestsAfterReject = countNetworkRequests((reject?.status === "Completed" ? reject.networkRequests ?? [] : [])
    .filter(request => ["analytics", "advertising"].includes(request.assessment?.kind)));
  const beforeIssues = cookies.before?.filter(cookie => cookie.assessment?.kind === "possibleIssue").length ?? 0;
  if (reviewItems.length === 0 && !trackingRequestsAfterReject && !beforeIssues &&
      !addedAfterReject && !addedAfterAccept) return null;

  return (
    <div className="tracking-cookie-review">
      {beforeIssues > 0 && (
        <p>{t("tracking.earlyIssues", { countLabel: t("tracking.cookieCount", { count: beforeIssues }) })}</p>
      )}
      {addedAfterReject > 0 && <p>{t("tracking.newAfterNo", { count: addedAfterReject })}</p>}
      {reviewItems.length > 0 && (
        <ul aria-label={t("tracking.rejectReview")}>
          {reviewItems.map(([key, count]) => <li key={key}>{t(`tracking.${key}`, { count })}</li>)}
        </ul>
      )}
      {trackingRequestsAfterReject > 0 && <p>{t("tracking.afterNoRequests", { count: trackingRequestsAfterReject })}</p>}
      {addedAfterAccept > 0 && <p>{t("tracking.newAfterYes", { count: addedAfterAccept })}</p>}
    </div>
  );
}

export default function TrackingOverview({ scanId }) {
  const { t, i18n } = useTranslation();
  const [snapshot, setSnapshot] = useState(null);

  useEffect(() => {
    const controller = new AbortController();
    async function load() {
      const [cookies, network, reject, accept] = await Promise.allSettled([
        getCookieObservations(scanId, controller.signal),
        getNetworkObservations(scanId, controller.signal),
        getRejectResult(scanId, controller.signal),
        getAcceptResult(scanId, controller.signal),
      ]);
      if (controller.signal.aborted) return;

      setSnapshot({
        scanId,
        baselineCookies: cookieList(cookies.value?.observations),
        beforeChoiceCookieSnapshotCount: cookies.value?.beforeChoiceCookieSnapshotCount,
        requests: Array.isArray(network.value?.observations) ? network.value.observations : null,
        scenarios: {
          reject: reject.value?.reject,
          accept: accept.value?.accept,
          scenarioLoadFailed: reject.status === "rejected" || accept.status === "rejected",
        },
      });
    }
    void load();
    return () => controller.abort();
  }, [scanId]);

  const current = snapshot?.scanId === scanId ? snapshot : null;
  const { reject, accept } = current?.scenarios ?? {};
  const cookies = current && {
    before: current.baselineCookies,
    reject: reject?.status === "Completed" ? cookieList(reject.cookies) : null,
    accept: accept?.status === "Completed" ? cookieList(accept.cookies) : null,
  };

  return (
    <ConsentFindings
      scanId={current?.scanId} scenarioResults={current?.scenarios} summarizeNetwork={Array.isArray(current?.requests)}
    >
      {({ bannerFinding, analysis, hasNetworkReview }) => (
        <section className="result-group tracking-overview" aria-label={t("tracking.title")}>
          <header className="result-group-heading"><h2>{t("tracking.title")}</h2></header>
          {current ? (
            <>
              <div className="tracking-summary">
                <ConsentResultLoader scanId={scanId} reject={reject} bannerFinding={bannerFinding} />
                <CookieReview cookies={cookies} reject={reject} accept={accept} />
                <CookieMeasurements cookies={cookies} reject={reject} accept={accept}
                  snapshotCount={current.beforeChoiceCookieSnapshotCount} />
                <CookieInformationOverview scanId={scanId} compact />
                <ThirdPartyOverviewLoader scanId={scanId} needsReview={hasNetworkReview} requestsByState={{
                  BeforeConsent: current.requests,
                  Rejected: reject?.status === "Completed" ? reject.networkRequests : null,
                  Accepted: accept?.status === "Completed" ? accept.networkRequests : null,
                }} />
                <p className="tracking-note">{t("tracking.note")}</p>
              </div>
              <div className="tracking-disclosures">
                <details>
                  <summary>{t("tracking.technical")}</summary>
                  <div lang="en">
                    <div className="observation-card">
                      {current.requests
                        ? <NetworkObservations observations={current.requests} />
                        : <p lang={i18n.resolvedLanguage}>{t("tracking.networkUnavailable")}</p>}
                    </div>
                    {reject?.status === "Completed" && <RejectResult reject={reject} showCookies={false} />}
                    {accept?.status === "Completed" && <AcceptResult accept={accept} showCookies={false} />}
                    {analysis}
                  </div>
                </details>
              </div>
            </>
          ) : <p role="status">{t("tracking.loading")}</p>}
        </section>
      )}
    </ConsentFindings>
  );
}
