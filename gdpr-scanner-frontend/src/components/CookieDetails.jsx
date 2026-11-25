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
  if (language !== "sv" && assessment.label) return assessment.label;
  if (assessment.kind === "manualReview") {
    if (assessment.purpose === "security") return t("cookie.badge.securityReview");
    if (assessment.purpose === "consentManagement") return t("cookie.badge.consentReview");
    return t(assessment.catalogHint ? "cookie.badge.possiblePurpose" : "external.kind.unknown");
  }
  if (assessment.kind === "savesChoice") return t("cookie.badge.savesChoice");
  if (assessment.kind === "possibleIssue") return t("finding.type.PotentialIssue");
  if (assessment.kind === "observed" && assessment.purpose === "analytics") return t("external.kind.analytics");
  return t("cookie.badge.observed");
}

function assessmentReason(assessment, i18n, t, registryCategory) {
  if (!assessment) return { text: t("cookie.reason.noAssessment") };
  // Older saved responses predate reason codes. Keep their original evidence available.
  let code = assessment.reasonCode;
  if (!code && assessment.reason?.startsWith("The registry suggests a purpose.")) code = "registryHint";
  if (code === "registryHint" && assessment.catalogHint?.category === "Functional") code = "registryFunctional";
  const key = `cookie.reason.${code}`;
  if (code && i18n.exists(key)) return { text: t(key, { category: registryCategory }) };
  if (i18n.resolvedLanguage !== "sv" && assessment.reason) return { text: assessment.reason };
  if (assessment.catalogHint) return {
    text: t(assessment.catalogHint.category === "Functional" ? "cookie.reason.registryFunctional" : "cookie.reason.registryHint", {
      category: registryCategory,
    }),
    original: assessment.reason,
  };
  return { text: t("cookie.reason.legacy"), original: assessment.reason };
}

export default function CookieDetails({ cookie, hideAssessmentBadge = false, hideConsentState = false }) {
  const { t, i18n } = useTranslation();
  const { assessment } = cookie;
  const hint = assessment?.catalogHint;
  const category = t(`cookie.category.${assessment?.consentCategory}`, { defaultValue: "" });
  const purpose = category
    ? t("cookie.preference", { category })
    : t(`cookie.purpose.${assessment?.purpose}`, { defaultValue: "" });
  const registryCategoryKey = `cookie.registry.category.${hint?.category}`;
  const registryCategory = hint ? t(registryCategoryKey, { defaultValue: t("cookie.unknown") }) : null;
  const reason = assessmentReason(assessment, i18n, t, registryCategory);
  const locale = i18n.resolvedLanguage === "sv" ? "sv-SE" : "en-GB";
  const formatFlag = value => t(typeof value !== "boolean" ? "cookie.unavailable" : value ? "cookie.yes" : "cookie.no");

  return (
    <details className="tracking-cookie">
      <summary>
        <strong>{cookie.name}</strong> — {cookie.domain}{" "}
        {!hideAssessmentBadge && (assessment
          ? <span className="cookie-assessment-badge" data-kind={assessment.kind}>{assessmentLabel(assessment, i18n.resolvedLanguage, t)}</span>
          : !hideConsentState && <ConsentStateBadge consentState={cookie.consentState} />)}
      </summary>
      <p className="cookie-assessment-reason">{reason.text}</p>
      <dl className="cookie-purpose-details">
        {purpose && assessment?.purpose !== "unknown" && (
          <div><dt>{t("cookie.likelyPurpose")}</dt><dd>{purpose}</dd></div>
        )}
        <div><dt>{t("cookie.observed")}</dt><dd>{t(`tracking.${observedKeys[cookie.consentState]}`, { defaultValue: t("cookie.unknown") })}</dd></div>
        {hint && <>
          <div><dt>{t("cookie.registryCategory")}</dt><dd>{registryCategory}</dd></div>
          <div><dt>{t("cookie.matchBasis")}</dt><dd>{t(hint.domainMatched ? "cookie.registryDomain" : "cookie.registryName")}</dd></div>
        </>}
        {(hint?.sourceUrl || assessment?.sourceUrl) && (
          <div><dt>{t("cookie.source")}</dt><dd className="cookie-sources">
            {hint?.sourceUrl && <a href={hint.sourceUrl} target="_blank" rel="noreferrer">Open Cookie Database</a>}
            {assessment?.sourceUrl && <a href={assessment.sourceUrl} target="_blank" rel="noreferrer">{t("cookie.provider")}</a>}
          </dd></div>
        )}
      </dl>
      <details className="cookie-technical">
        <summary>{t("cookie.technical")}</summary>
        <dl>
          <div><dt>{t("cookie.partyLabel")}</dt><dd>{t(`cookie.party.${cookie.partyType}`, { defaultValue: t("cookie.party.unknown") })}</dd></div>
          <div><dt>{t("cookie.path")}</dt><dd>{cookie.path || t("cookie.unavailable")}</dd></div>
          <div><dt>Secure</dt><dd>{formatFlag(cookie.secure)}</dd></div>
          <div><dt>HttpOnly</dt><dd>{formatFlag(cookie.httpOnly)}</dd></div>
          <div><dt>SameSite</dt><dd>{cookie.sameSite ?? t("cookie.unavailable")}</dd></div>
          <div><dt>{t("cookie.expiry")}</dt><dd>{formatExpiry(cookie.expiresAtUtc, locale, t)}</dd></div>
          {hint?.service && <div><dt>{t("cookie.registryService")}</dt><dd>{hint.service}</dd></div>}
          {hint && !i18n.exists(registryCategoryKey) && <div><dt>{t("cookie.originalCategory")}</dt><dd>{hint.category}</dd></div>}
        </dl>
        {reason.original && <div className="cookie-original-reason">
          <strong>{t("cookie.originalReason")}</strong>
          <p lang="en">{reason.original}</p>
        </div>}
      </details>
    </details>
  );
}
