import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import { getAcceptResult, getConsentComparisonFindings, getRejectResult } from "../api/scanApi";

import ConsentStateBadge from "./ConsentStateBadge";
import CookieDetails from "./CookieDetails";
import VisitorChoiceText from "./VisitorChoiceText";
import { cookiesOnlyInMeasurement } from "./cookiesOnlyInMeasurement";
import NetworkRequestDetails from "./NetworkRequestDetails";

const passiveWordingRuleId = "CONSENT-BANNER-001";
const thirdPartyBeforeRuleId = "CONSENT-REQUEST-004";
const remainingRequestsRuleId = "CONSENT-REQUEST-001";

function presentedInNetworkTable(finding, scenarios) {
  const comparisons = {
    "CONSENT-REQUEST-001": ["reject", "remainingRequests"],
    "CONSENT-REQUEST-002": ["accept", "addedRequests"],
    "CONSENT-REQUEST-003": ["accept", "addedRequests"],
  };
  const source = comparisons[finding.ruleId];
  if (!source) return false;
  const [scenario, group] = source;
  const result = scenarios?.[scenario];
  return result?.status === "Completed" && Array.isArray(result.comparison?.[group]);
}

export default function ConsentFindings({ scanId, scenarioResults, summarizeNetwork = false, partitionFindings = false, children }) {
  const [snapshot, setSnapshot] = useState(null);

  useEffect(() => {
    if (!scanId) return;

    const controller = new AbortController();
    let isActive = true;

    async function loadFindings() {
      try {
        // Reuse the overview's scenario results when the caller has already loaded them.
        const [findingsResponse, rejectResponse, acceptResponse] = await Promise.allSettled([
          getConsentComparisonFindings(scanId, controller.signal),
          scenarioResults ? undefined : getRejectResult(scanId, controller.signal),
          scenarioResults ? undefined : getAcceptResult(scanId, controller.signal),
        ]);
        if (findingsResponse.status === "rejected") throw findingsResponse.reason;
        const findings = findingsResponse.value;
        if (!Array.isArray(findings)) {
          throw new Error("Could not load consent findings.");
        }
        if (isActive) setSnapshot({
          scanId,
          findings,
          ...(scenarioResults ?? {
            reject: rejectResponse.value?.reject,
            accept: acceptResponse.value?.accept,
            scenarioLoadFailed: rejectResponse.status === "rejected" || acceptResponse.status === "rejected",
          }),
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
  }, [scanId, scenarioResults]);

  const current = snapshot?.scanId === scanId ? snapshot : null;
  const findings = current?.findings?.filter(finding =>
    typeof finding.ruleId === "string" && finding.ruleId.startsWith("CONSENT-")) ?? [];
  const bannerFinding = children ? findings.find(finding => finding.ruleId === passiveWordingRuleId) : null;
  const networkFinding = summarizeNetwork ? findings.find(finding => finding.ruleId === thirdPartyBeforeRuleId) : null;
  const detailFindings = findings.filter(finding =>
    finding !== bannerFinding && finding !== networkFinding &&
    !(partitionFindings && (presentedInNetworkTable(finding, current) || presentedInCookieTable(finding, current))) &&
    !(partitionFindings && finding.ruleId === "CONSENT-COOKIE-002" &&
      (!supportsCookieOnlyAfterYes(current) || finding.supportingObservationIds.length === 0)));
  const analysis = scanId ? (
    <ConsentAnalysis
      current={current}
      findings={detailFindings}
      hasSummaryFinding={Boolean(bannerFinding || networkFinding)}
      showCoverage={!children}
      showAddedCookieNote={!scenarioResults}
    />
  ) : null;

  // Share one response between the finding in the overview and the detailed analysis.
  return children ? children({
    bannerFinding: bannerFinding ? <ConsentFinding finding={bannerFinding} compact /> : null,
    hasNetworkReview: Boolean(networkFinding),
    cookieFindings: partitionFindings && scanId
      ? <FindingsDisclosure current={current} findings={detailFindings.filter(finding => finding.ruleId.startsWith("CONSENT-COOKIE-"))} kind="cookies" />
      : null,
    analysis: partitionFindings
      ? scanId && <FindingsDisclosure current={current} findings={detailFindings.filter(finding => !finding.ruleId.startsWith("CONSENT-COOKIE-"))} kind="requests" />
      : analysis,
  }) : analysis;
}

function presentedInCookieTable(finding, scenarios) {
  if (finding.ruleId === "CONSENT-COOKIE-002") return cookiesOnlyInMeasurement(
    scenarios?.baselineCookies, scenarios?.reject, scenarios?.accept, "Accepted") !== null;
  const source = {
    "CONSENT-COOKIE-001": ["reject", "remainingCookies"],
    "CONSENT-COOKIE-000": ["accept", "addedCookies"],
  }[finding.ruleId];
  if (!source) return false;
  const [scenario, group] = source;
  const result = scenarios?.[scenario];
  return result?.status === "Completed" && Array.isArray(result.comparison?.[group]);
}

function supportsCookieOnlyAfterYes(scenarios) {
  return scenarios?.baselineCookiesMeasured === true &&
    [scenarios.reject, scenarios.accept].every(result =>
      result?.status === "Completed" && result.comparison != null && Array.isArray(result.cookies));
}

function CookieOnlyAfterAccept({ finding, cookies }) {
  const { t } = useTranslation();
  const ids = [...new Set(finding.supportingObservationIds)];
  const cookiesById = new Map((Array.isArray(cookies) ? cookies : []).map(cookie => [cookie.id, cookie]));
  const evidenceById = new Map((finding.evidence ?? []).map(item => [item.observationId, item]));
  return (
    <article className="tracking-cookie-only" aria-label={t("cookies.onlyAfterYes.badge")}>
      <span className="tracking-cookie-only-badge"><VisitorChoiceText text={t("cookies.onlyAfterYes.badge")} state="Accepted" /></span>
      <p><VisitorChoiceText text={t("cookies.onlyAfterYes.description", { count: ids.length })} states={["Accepted", "Rejected"]} /></p>
      <details>
        <summary>{t("cookies.showList", { count: ids.length })}</summary>
        <ul className="network-request-list">
          {ids.map(id => <li key={id}>{cookiesById.has(id)
            ? <CookieDetails cookie={cookiesById.get(id)} />
            : <ObservationEvidence evidence={evidenceById.get(id)} id={id} />}</li>)}
        </ul>
      </details>
    </article>
  );
}

function FindingsDisclosure({ current, findings, kind }) {
  const { t } = useTranslation();
  if (!current || current.error) {
    return kind === "requests" ? <p role={current?.error ? "alert" : "status"}>{t(current?.error ? "measurement.findingsError" : "measurement.findingsLoading")}</p> : null;
  }
  if (findings.length === 0) return null;
  const observations = findings.map(finding => finding.ruleId === "CONSENT-COOKIE-002" && finding.supportingObservationIds.length > 0
    ? <CookieOnlyAfterAccept key={finding.ruleId} finding={finding} cookies={current.accept?.cookies} />
    : <ConsentFinding key={finding.ruleId + finding.supportingObservationIds.join("-")} finding={finding} />);
  return kind === "cookies" ? <div className="tracking-cookie-observations">{observations}</div> : (
    <details className="tracking-findings">
      <summary>{t("comparison.requests.findings")}</summary>
      {observations}
    </details>
  );
}

function ConsentAnalysis({ current, findings, hasSummaryFinding, showCoverage, showAddedCookieNote }) {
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

  const { reject, accept } = current;
  const rejectCompared = reject?.status === "Completed" && reject.comparison != null;
  const acceptCompared = accept?.status === "Completed" && accept.comparison != null;
  const limited = current.scenarioLoadFailed || !rejectCompared || !acceptCompared;
  const addedCookies = acceptCompared && Array.isArray(accept.comparison.addedCookies)
    ? accept.comparison.addedCookies.length : null;

  return (
    <section>
      <h2>Consent analysis</h2>

      {showCoverage && limited && (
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

      {showAddedCookieNote && addedCookies !== null && addedCookies > 0 && (
        <p>{addedCookies} {addedCookies === 1 ? "cookie was" : "cookies were"} added after acceptance compared with Before consent.
          {" "}Their purposes and whether they require consent need manual review.</p>
      )}

      {findings.length === 0 && (
        <p>{hasSummaryFinding
          ? "No additional consent findings were returned."
          : limited
            ? "No consent-related findings are available from the rules that could be evaluated. Some rules require comparisons that were unavailable."
            : "No consent-related findings were returned for the completed comparisons. This does not confirm that the website meets consent requirements."}</p>
      )}

      {showCoverage && findings.length > 0 && (
        <p>Use these findings to decide what to review. GDPR compliance requires a separate assessment.</p>
      )}

      {findings.map((finding) => (
        <ConsentFinding
          key={finding.ruleId + finding.supportingObservationIds.join("-")}
          finding={finding}
        />
      ))}
    </section>
  );
}

function ConsentFinding({ finding, compact = false }) {
  const { t } = useTranslation();
  // Older responses may contain only observation IDs. Keep those references available.
  const evidenceById = new Map(
    (finding.evidence ?? []).map((evidence) => [evidence.observationId, evidence]),
  );

  const isPassiveWording = finding.ruleId === passiveWordingRuleId;
  // Older saved findings may label generic request overlap as a potential issue.
  const type = finding.ruleId === remainingRequestsRuleId ? "ManualReviewRequired" : finding.type;

  const description = (
    <p>
      {t(`finding.${finding.ruleId}.description`, { defaultValue: finding.description })}
      {isPassiveWording && (
        <>{" "}<a href="https://pts.se/internet-och-telefoni/kakor-cookies/" target="_blank" rel="noreferrer">{t("finding.pts")}</a></>
      )}
    </p>
  );
  const evidenceList = finding.supportingObservationIds.length > 0 && (
    <ul>
      {finding.supportingObservationIds.map(id => (
        <li key={id}><ObservationEvidence evidence={evidenceById.get(id)} id={id} /></li>
      ))}
    </ul>
  );

  if (compact) {
    return (
      <details className="consent-wording">
        <summary>{t("finding.bannerDisclosure")}</summary>
        {evidenceList}
        {description}
      </details>
    );
  }

  return (
    <article className="finding-card consent-finding" data-type={type}>
      <h3>{t(`finding.${finding.ruleId}.title`, { defaultValue: finding.title })}</h3>
      <p><strong>{t(`finding.type.${type}`, { defaultValue: t("finding.type.unknown") })}</strong></p>
      {description}
      {finding.ruleId === "CONSENT-COOKIE-002" && (
        <p>{t("comparison.cookieFindingBasis")}</p>
      )}

      {evidenceList && (
        <details className="finding-evidence" open={isPassiveWording || undefined}>
          <summary>{t("comparison.supportingObservations", { count: finding.supportingObservationIds.length })}</summary>
          {evidenceList}
        </details>
      )}
    </article>
  );
}

function ObservationEvidence({ evidence, id }) {
  const { t } = useTranslation();
  if (!evidence) {
    return <>Observation details unavailable (reference <code>{id}</code>)</>;
  }

  if (evidence.kind === "ConsentBanner") {
    return (
      <>
        <strong>{t("finding.originalBanner")}</strong>
        <blockquote>{evidence.matchedText}</blockquote>
        {evidence.sourcePageUrl && <div>{evidence.sourcePageUrl}</div>}
      </>
    );
  }

  if (evidence.kind === "NetworkRequest") {
    return <NetworkRequestDetails request={evidence} showDomain showConsent />;
  }

  return (
    <>
      {evidence.kind === "Cookie" && (
        <>
          <strong>Cookie {evidence.cookieName}</strong> ({evidence.domain})
          {evidence.cookiePath && <> · Path {evidence.cookiePath}</>}
          {typeof evidence.secure === "boolean" && (
            <> · {evidence.secure ? "Secure attribute present" : "Secure attribute missing"}</>
          )}
        </>
      )}
      {" "}<ConsentStateBadge consentState={evidence.consentState} />
    </>
  );
}
