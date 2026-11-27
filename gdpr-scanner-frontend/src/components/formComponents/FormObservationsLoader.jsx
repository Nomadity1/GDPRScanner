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
          !Array.isArray(result.findings)
        )
          throw new Error("Could not load the form results.");
        if (isActive)
          setSnapshot({
            scanId,
            status: result.status ?? "Completed",
            observations: result.observations,
            findings: result.findings,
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
  const formCount =
    current?.observations?.filter((observation) => !observation.isStandalone)
      .length ?? 0;
  const formFieldCount =
    current?.observations?.reduce(
      (total, observation) =>
        !observation.isStandalone
          ? total + (observation.fieldObservations?.length ?? 0)
          : total,
      0,
    ) ?? 0;
  const standaloneFieldCount =
    current?.observations?.reduce(
      (total, observation) =>
        observation.isStandalone
          ? total + (observation.fieldObservations?.length ?? 0)
          : total,
      0,
    ) ?? 0;
  const formState = formCount > 0 ? "Detected" : "NotDetected";
  const formFieldState = formFieldCount > 0 ? "Detected" : "NotDetected";
  const standaloneFieldState =
    standaloneFieldCount > 0 ? "Detected" : "NotDetected";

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
          <>
          {/* FORM AND FIELDS OVERVIEW */}
            <div>
              <h3 className="form-summary-title">{t("forms.summary.title")}</h3>
            </div>
            {current.observations.length > 0 && (
              <div className="consent-table-frame form-summary-frame">
                <table
                  className="consent-table form-summary-table"
                  aria-label={t("forms.summary")}
                >
                  <thead>
                    <tr>
                      <th scope="col">{t("forms.summary.count")}</th>
                      <th scope="col">{t("forms.summary.metric")}</th>
                      <th scope="col">{t("forms.summary.status")}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {/* FORMS  */}
                    <tr>
                      <td>
                        <strong>{formCount}</strong>
                      </td>
                      <th scope="row">
                        <strong>{t("forms.summary.forms")}</strong>
                      </th>
                      <td>
                        <span
                          className="consent-table-status"
                          data-state={formState}
                        >
                          <span
                            className="consent-control-icon"
                            aria-hidden="true"
                          >
                            {formState === "Detected" ? "✓" : "✕"}
                          </span>
                          {t(`forms.state.${formState}`)}
                        </span>
                      </td>
                    </tr>
                    {/* FORM FIELDS */}
                    <tr>
                      <td>
                        <strong>{formFieldCount}</strong>
                      </td>
                      <th scope="row">
                        <strong>{t("forms.summary.formFields")}</strong>
                      </th>
                      <td>
                        <span
                          className="consent-table-status"
                          data-state={formFieldState}
                        >
                          <span
                            className="consent-control-icon"
                            aria-hidden="true"
                          >
                            {formFieldState === "Detected" ? "✓" : "✕"}
                          </span>
                          {t(`forms.state.fields.${formFieldState}`)}
                        </span>
                      </td>
                    </tr>
                    {/* STANDALONE FIELDS */}
                    <tr>
                      <td>
                        <strong>{standaloneFieldCount}</strong>
                      </td>
                      <th scope="row">
                        <strong>{t("forms.summary.standaloneFields")}</strong>
                      </th>
                      <td>
                        <span
                          className="consent-table-status"
                          data-state={standaloneFieldState}
                        >
                          <span
                            className="consent-control-icon"
                            aria-hidden="true"
                          >
                            {standaloneFieldState === "Detected" ? "✓" : "✕"}
                          </span>
                          {t(`forms.state.fields.${standaloneFieldState}`)}
                        </span>
                      </td>
                    </tr>
                  </tbody>
                </table>
              </div>
            )}
            {/* FORM AND FIELDS DETAILS */}
            <FormObservations
              observations={current.observations}
              findings={current.findings}
            />
          </>
        )}
      </div>
    </section>
  );
}
