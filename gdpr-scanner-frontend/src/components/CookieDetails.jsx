import ConsentStateBadge from "./ConsentStateBadge";

const partyLabels = { FirstParty: "First party", ThirdParty: "Third party" };
const observedLabels = {
  BeforeConsent: "Before the visitor chose",
  Rejected: "After the visitor said no",
  Accepted: "After the visitor said yes",
};
const consentCategoryLabels = {
  functional: "Functional",
  preferences: "Preferences",
  statistics: "Statistics",
  "statistics-anonymous": "Anonymous statistics",
  marketing: "Marketing",
};
const purposeLabels = {
  consentManagement: "Remember the visitor’s cookie preference",
  security: "Security",
  analytics: "Analytics",
};

function formatExpiry(value) {
  if (value === null) return "Session cookie";
  const expiry = new Date(value);
  if (Number.isNaN(expiry.getTime())) return "Unavailable";
  return new Intl.DateTimeFormat("en-GB", {
    dateStyle: "medium", timeStyle: "short", timeZone: "UTC",
  }).format(expiry) + " UTC";
}

function formatFlag(value) {
  if (typeof value !== "boolean") return "Unavailable";
  return value ? "Yes" : "No";
}

export default function CookieDetails({ cookie }) {
  const { assessment } = cookie;
  const category = consentCategoryLabels[assessment?.consentCategory];
  const purpose = category
    ? `Remembers the visitor’s consent setting for the ${category} category`
    : purposeLabels[assessment?.purpose];
  return (
    <details className="tracking-cookie">
      <summary>
        <strong>{cookie.name}</strong> — {cookie.domain}{" "}
        {assessment
          ? <span className="cookie-assessment-badge" data-kind={assessment.kind}>{assessment.label}</span>
          : <ConsentStateBadge consentState={cookie.consentState} />}
      </summary>
      {assessment && (
        <>
          <dl>
            <div>
              <dt>{assessment.catalogHint && !purpose ? "Registry category" : "Likely purpose"}</dt>
              <dd>{purpose ?? assessment.catalogHint?.category ?? "Unknown"}</dd>
            </div>
            <div><dt>Observed</dt><dd>{observedLabels[cookie.consentState] ?? "Unknown"}</dd></div>
          </dl>
          <p className="cookie-assessment-reason">
            {category && <><strong>Basis</strong><br /></>}
            {assessment.reason}
            {assessment.sourceUrl && (
              <> <a href={assessment.sourceUrl} target="_blank" rel="noreferrer">Provider documentation</a></>
            )}
          </p>
        </>
      )}
      {assessment?.catalogHint && (
        <p className="cookie-assessment-reason">
          The registry lists {assessment.catalogHint.service} under {assessment.catalogHint.category}.
          {" "}{assessment.catalogHint.domainMatched ? "The cookie name and domain match." : "The entry matches the cookie name."}
          {" "}<a href={assessment.catalogHint.sourceUrl} target="_blank" rel="noreferrer">Open Cookie Database</a>
        </p>
      )}
      <dl>
        <div><dt>Party type</dt><dd>{partyLabels[cookie.partyType] ?? "Unknown party"}</dd></div>
        <div><dt>Path</dt><dd>{cookie.path || "Unavailable"}</dd></div>
        <div><dt>Expiry</dt><dd>{formatExpiry(cookie.expiresAtUtc)}</dd></div>
        <div><dt>Secure</dt><dd>{formatFlag(cookie.secure)}</dd></div>
        <div><dt>HttpOnly</dt><dd>{formatFlag(cookie.httpOnly)}</dd></div>
        <div><dt>SameSite</dt><dd>{cookie.sameSite ?? "Unavailable"}</dd></div>
      </dl>
    </details>
  );
}
