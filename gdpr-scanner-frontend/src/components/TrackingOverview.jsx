import { useEffect, useId, useState } from "react";
import { useTranslation } from "react-i18next";
import { getAcceptResult, getCookieObservations, getNetworkObservations, getRejectResult } from "../api/scanApi";
import ConsentFindings from "./ConsentFindings";
import ConsentResultLoader from "./ConsentResultLoader";
import CookieInformationOverview from "./CookieInformationOverview";
import CookieMeasurements from "./CookieMeasurements";
import CookiesInfo from "./CookiesInfo";
import NetworkMeasurements from "./NetworkMeasurements";
import MeasurementInfo from "./MeasurementInfo";
import TrackingComparisons from "./TrackingComparisons";
import ThirdPartyOverviewLoader from "./ThirdPartyOverviewLoader";
import "./ConsentResult.css";
import "./TrackingOverview.css";

function cookieList(value) {
  return Array.isArray(value) ? value : null;
}

export default function TrackingOverview({ scanId }) {
  const { t } = useTranslation();
  const cookieHeadingId = useId();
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
          baselineCookiesMeasured: Array.isArray(cookies.value?.observations),
          baselineCookies: cookieList(cookies.value?.observations),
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
      scanId={current?.scanId} scenarioResults={current?.scenarios} summarizeNetwork={Array.isArray(current?.requests)} partitionFindings
    >
      {({ bannerFinding, cookieFindings, analysis }) => (
        <section className="result-group tracking-overview" aria-label={t("tracking.title")}>
          <header className="result-group-heading"><h2>{t("tracking.title")}</h2></header>
          {current ? (
            <>
              <div className="tracking-sections">
                <ConsentResultLoader scanId={scanId} reject={reject} bannerFinding={bannerFinding} />
                <section className="tracking-cookie-card" aria-labelledby={cookieHeadingId}>
                  <header className="consent-card-heading">
                    <span className="consent-card-icon" aria-hidden="true"><span className="consent-cookie-icon" /></span>
                    <h3 id={cookieHeadingId}>{t("tracking.cookieSection")}</h3>
                    <CookiesInfo />
                  </header>
                  <CookieMeasurements cookies={cookies} reject={reject} accept={accept}
                    snapshotCount={current.beforeChoiceCookieSnapshotCount} />
                  <TrackingComparisons kind="cookies" reject={reject} accept={accept} beforeCookies={current.baselineCookies} />
                  {cookieFindings}
                  <CookieInformationOverview scanId={scanId} compact />
                </section>
                <ThirdPartyOverviewLoader scanId={scanId} requestsByState={{
                  BeforeConsent: current.requests,
                  Rejected: reject?.status === "Completed" ? reject.networkRequests : null,
                  Accepted: accept?.status === "Completed" ? accept.networkRequests : null,
                }}>
                  <div className="tracking-disclosures tracking-technical">
                    <details>
                      <summary><span className="tracking-technical-label">
                        <span>{t("tracking.technical")}</span>
                        <MeasurementInfo inline />
                      </span></summary>
                      <NetworkMeasurements before={current.requests} reject={reject} accept={accept} />
                      <TrackingComparisons kind="requests" reject={reject} accept={accept} />
                      {analysis}
                    </details>
                  </div>
                </ThirdPartyOverviewLoader>
              </div>
            </>
          ) : <p role="status">{t("tracking.loading")}</p>}
        </section>
      )}
    </ConsentFindings>
  );
}
