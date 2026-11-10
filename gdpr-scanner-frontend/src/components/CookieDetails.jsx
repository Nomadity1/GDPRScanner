import ConsentStateBadge from "./ConsentStateBadge";

const partyLabels = { FirstParty: "First party", ThirdParty: "Third party" };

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
  return (
    <details className="tracking-cookie">
      <summary>
        <strong>{cookie.name}</strong> — {cookie.domain}{" "}
        <ConsentStateBadge consentState={cookie.consentState} />
      </summary>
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
