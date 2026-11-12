import { useTranslation } from "react-i18next";
import "./ConsentStateBadge.css";

const states = new Set(["BeforeConsent", "Rejected", "Accepted", "NotAttempted"]);

export default function ConsentStateBadge({ consentState }) {
  const { t } = useTranslation();
  const state = states.has(consentState) ? consentState : "Unknown";

  return (
    <span
      className={`consent-state consent-state--${state}`}
      data-testid="consent-state"
    >
      {t(`consent.state.${state}`)}
    </span>
  );
}
