import { useTranslation } from "react-i18next";
import ConsentStateBadge from "./ConsentStateBadge";

const observedKeys = { BeforeConsent: "before", Rejected: "reject", Accepted: "accept" };

function formatExpiry(value, locale, t) {
  if (value === null) return t("cookie.session");
  const expiry = new Date(value);
  if (Number.isNaN(expiry.getTime())) return t("cookie.unavailable");
  return new Intl.DateTimeFormat(locale, {
    dateStyle: "medium", timeStyle: "short", timeZone: "UTC",
  }).format(expiry) + " UTC";
}

function assessmentLabel(assessment, language, t) {
  if (language !== "sv") return assessment.label;
  if (assessment.kind === "manualReview") {
    if (assessment.purpose === "security") return t("cookie.badge.securityReview");
    if (assessment.purpose === "consentManagement") return t("cookie.badge.consentReview");
    return t(assessment.catalogHint ? "cookie.badge.possiblePurpose" : "external.kind.unknown");
  }
  if (assessment.kind === "savesChoice") return t("cookie.badge.savesChoice");
  if (assessment.kind === "possibleIssue") return t("finding.type.PotentialIssue");
  if (assessment.kind === "observed" && assessment.purpose === "analytics") return t("external.kind.analytics");
  return assessment.label;
}

export default function CookieDetails({ cookie, addedSinceBefore = false }) {
  const { t, i18n } = useTranslation();
  const { assessment } = cookie;
  const category = t(`cookie.category.${assessment?.consentCategory}`, { defaultValue: "" });
  const purpose = category
    ? t("cookie.preference", { category })
    : t(`cookie.purpose.${assessment?.purpose}`, { defaultValue: "" });
  const locale = i18n.resolvedLanguage === "sv" ? "sv-SE" : "en-GB";
  const formatFlag = value => t(typeof value !== "boolean" ? "cookie.unavailable" : value ? "cookie.yes" : "cookie.no");

  return (
    <details className="tracking-cookie">
      <summary>
        <strong>{cookie.name}</strong> — {cookie.domain}{" "}
        {assessment
          ? <span className="cookie-assessment-badge" data-kind={assessment.kind}>{assessmentLabel(assessment, i18n.resolvedLanguage, t)}</span>
          : <ConsentStateBadge consentState={cookie.consentState} />}
        {addedSinceBefore && <span className="tracking-cookie-new">{t("cookie.addedSinceBefore")}</span>}
      </summary>
      {assessment && (
        <>
          <dl>
            <div>
              <dt>{t(assessment.catalogHint && !purpose ? "cookie.registryCategory" : "cookie.likelyPurpose")}</dt>
              <dd>{purpose || assessment.catalogHint?.category || t("cookie.unknown")}</dd>
            </div>
            <div>
              <dt>{t("cookie.observed")}</dt>
              <dd>{t(`tracking.${observedKeys[cookie.consentState]}`, { defaultValue: t("cookie.unknown") })}</dd>
            </div>
          </dl>
          <p className="cookie-assessment-reason">
            {category && <><strong>{t("cookie.basis")}</strong><br /></>}
            <span lang="en">{assessment.reason}</span>
            {assessment.sourceUrl && (
              <> <a href={assessment.sourceUrl} target="_blank" rel="noreferrer">{t("cookie.provider")}</a></>
            )}
          </p>
        </>
      )}
      {assessment?.catalogHint && (
        <p className="cookie-assessment-reason">
          {t("cookie.registry", assessment.catalogHint)}
          {" "}{t(assessment.catalogHint.domainMatched ? "cookie.registryDomain" : "cookie.registryName")}
          {" "}<a href={assessment.catalogHint.sourceUrl} target="_blank" rel="noreferrer">Open Cookie Database</a>
        </p>
      )}
      <dl>
        <div><dt>{t("cookie.partyLabel")}</dt><dd>{t(`cookie.party.${cookie.partyType}`, { defaultValue: t("cookie.party.unknown") })}</dd></div>
        <div><dt>{t("cookie.path")}</dt><dd>{cookie.path || t("cookie.unavailable")}</dd></div>
        <div><dt>{t("cookie.expiry")}</dt><dd>{formatExpiry(cookie.expiresAtUtc, locale, t)}</dd></div>
        <div><dt>Secure</dt><dd>{formatFlag(cookie.secure)}</dd></div>
        <div><dt>HttpOnly</dt><dd>{formatFlag(cookie.httpOnly)}</dd></div>
        <div><dt>SameSite</dt><dd>{cookie.sameSite ?? t("cookie.unavailable")}</dd></div>
      </dl>
    </details>
  );
}
