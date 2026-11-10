import "./ConsentStateBadge.css";

const labels = {
  BeforeConsent: "Before consent",
  Rejected: "Rejected",
  Accepted: "Accepted",
  NotAttempted: "Consent not attempted",
  Unknown: "Consent state unknown",
};

export default function ConsentStateBadge({ consentState }) {
  const state = Object.hasOwn(labels, consentState) ? consentState : "Unknown";

  return (
    <span
      className={`consent-state consent-state--${state}`}
      data-testid="consent-state"
    >
      {labels[state]}
    </span>
  );
}
