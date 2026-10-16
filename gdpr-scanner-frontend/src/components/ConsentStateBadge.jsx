import "./ConsentStateBadge.css";

const labels = {
  BeforeConsent: "Before consent",
  Rejected: "Rejected",
  Accepted: "Accepted",
  Unknown: "Unknown",
};

export default function ConsentStateBadge({ consentState }) {
  const state = labels[consentState] ? consentState : "Unknown";

  return (
    <span
      className={`consent-state consent-state--${state}`}
      data-testid="consent-state"
    >
      {labels[state]}
    </span>
  );
}
