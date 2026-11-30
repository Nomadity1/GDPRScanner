import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import { getFormObservations } from "../../api/scanApi";
import FormObservations from "./FormObservations";
import FormInfo from "../FormInfo";
import "../ConsentResult.css";
import "./FormObservations.css";

// Loads the form observations and form findings for a scan.
// Cancels obsolete requests and ignores responses from previous scans.
export default function FormObservationsLoader({ scanId }) {
  const { t } = useTranslation();
  const [snapshot, setSnapshot] = useState(null);

  useEffect(() => {
    if (!scanId) return;
    const controller = new AbortController();
    let isActive = true;

    async function loadResult() {
      try {
        const result = await getFormObservations(scanId, controller.signal);
        // Do not turn missing or malformed data into a misleading empty result.
        if (
          !Array.isArray(result.observations) ||
          !Array.isArray(result.findings) ||
          (result.bookingObservations != null && !Array.isArray(result.bookingObservations))
        )
          throw new Error("Could not load the form results.");
        if (isActive)
          setSnapshot({
            scanId,
            status: result.status ?? "Completed",
            observations: result.observations,
            findings: result.findings,
            // The legacy API field formerly contained booking observations only.
            externalServices: (result.bookingObservations ?? []).map(observation => ({
              ...observation, purpose: observation.purpose ?? "Booking",
            })),
            error: null,
          });
      } catch (error) {
        if (!isActive || controller.signal.aborted) return;
        setSnapshot({
          scanId,
          observations: null,
          findings: null,
          error:
            error?.status === 404 ? "forms.scanNotFound" : "forms.loadError",
        });
      }
    }

    void loadResult();
    return () => {
      isActive = false;
      controller.abort();
    };
  }, [scanId]);

  if (!scanId) return null;
  const current = snapshot?.scanId === scanId ? snapshot : null;
  return (
    <section className="result-group" aria-label={t("forms.title")}>
      <div className="consent-card form-card">
        <header className="consent-card-heading">
          <span className="consent-card-icon" aria-hidden="true">
            <svg
              className="form-icon"
              viewBox="0 0 24 24"
              width="24"
              height="24"
              fill="none"
              stroke="currentColor"
              strokeWidth="2"
              strokeLinecap="round"
              strokeLinejoin="round"
            >
              <rect x="4" y="3" width="16" height="18" rx="2" />
              <path d="M8 8h8M8 12h8M8 16h4" />
            </svg>
          </span>
          <h2>{t("forms.title")}</h2>
          <FormInfo />
        </header>
        {!current || current.error ? (
          <p role={current?.error ? "alert" : "status"}>
            {t(current?.error ?? "forms.loading")}
          </p>
        ) : current.status !== "Completed" ? (
          <p role="status">
            <strong>{t("forms.incomplete.title")}</strong><br />
            {t(`forms.incomplete.${current.status}`, { defaultValue: t("forms.incomplete.Failed") })}
          </p>
        ) : (
          <FormObservations key={scanId}
            observations={current.observations}
            findings={current.findings}
            externalServices={current.externalServices}
          />
        )}
      </div>
    </section>
  );
}
