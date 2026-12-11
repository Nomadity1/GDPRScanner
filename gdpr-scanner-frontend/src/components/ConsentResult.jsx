import { useId } from "react";
import { useTranslation } from "react-i18next";
import "./ConsentResult.css";
import CookieBannerInfo from "./CookieBannerInfo";

function controlStatus(detected) {
  if (typeof detected !== "boolean") return "NotChecked";
  return detected ? "Detected" : "NotDetected";
}

// Detection describes the available controls. The cookie table reports the measurements.
export default function ConsentResult({ consent, loading = false, requestError, reject, bannerFinding }) {
  const { t } = useTranslation();
  const headingId = useId();
  const state = requestError ? "Failed" : consent?.detectionStatus ?? "Unavailable";
  const detectedBanner = state === "Detected" ? consent : null;
  const rejectionStatus = reject?.status === "Completed" || detectedBanner?.rejectControlDetected
    ? "Detected"
    : detectedBanner?.settingsControlDetected ? "NotConfirmed" : controlStatus(detectedBanner?.rejectControlDetected);
  const settingsStatus = reject?.status === "Completed" && reject.rejectionMethod === "SettingsFlow"
    ? "Detected" : controlStatus(detectedBanner?.settingsControlDetected);
  const passiveStatus = bannerFinding ? "Detected" : controlStatus(detectedBanner?.passiveConsentWordingDetected);
  const passiveText = detectedBanner?.passiveConsentWordingText?.trim();
  const errorDetails = requestError || (state === "Failed" ? consent?.errorMessage?.trim() : null);
  const rows = [
    ["banner", state],
    ["accept", controlStatus(detectedBanner?.acceptControlDetected)],
    ["reject", rejectionStatus],
    ["settings", settingsStatus],
    ["passive", passiveStatus],
  ];

  return (
    <section className="consent-card" aria-labelledby={headingId}>
      <header className="consent-card-heading">
        <span className="consent-card-icon" aria-hidden="true"><span className="consent-cookie-icon" /></span>
        <h3 id={headingId}>{t("banner.title")}</h3>
        <CookieBannerInfo />
      </header>
      {!loading && state === "NotDetected" && (
        <p className="consent-banner-explanation">{t("banner.notDetectedExplanation")}</p>
      )}
      {loading ? <p role="status">{t("banner.loading")}</p> : (
        <div className="consent-table-frame">
          <table className="consent-table" aria-labelledby={headingId}>
            <thead>
              <tr>
                <th scope="col">{t("banner.check")}</th>
                <th scope="col">{t("banner.status")}</th>
              </tr>
            </thead>
            <tbody>
              {rows.map(([name, status]) => (
                <tr key={name}>
                  <th scope="row">
                    {t(`banner.control.${name}`)}
                    {name === "passive" && passiveStatus === "Detected" && (
                      bannerFinding || (passiveText && (
                        <details className="consent-wording">
                          <summary>{t("finding.bannerDisclosure")}</summary>
                          <blockquote>{passiveText}</blockquote>
                        </details>
                      ))
                    )}
                  </th>
                  <td>
                    <span className="consent-table-status" data-state={status} data-control={name}
                      role={status === "Failed" ? "alert" : undefined}>
                      {(status === "Detected" || status === "NotDetected") &&
                        (name !== "passive" || status === "Detected") && (
                        <span className="consent-control-icon" aria-hidden="true">
                          {name === "passive" ? "⚠" : status === "Detected" ? "✓" : "✕"}
                        </span>
                      )}
                      <span>{name === "banner" && requestError
                        ? t("banner.error")
                        : t(name === "passive" && ["Detected", "NotDetected"].includes(status)
                          ? `banner.passive.${status}` : `banner.state.${status}`,
                        { defaultValue: t("banner.state.unknown") })}</span>
                    </span>
                    {name === "passive" && status === "Detected" && (
                      <small className="consent-wording-review">{t("banner.reviewWording")}</small>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {consent?.sourcePageUrl && (
        <p className="consent-source consent-checked-page">
          <span>{t("banner.checkedPage")} {consent.sourcePageUrl}</span>
        </p>
      )}
      {errorDetails && (
        <details className="consent-source">
          <summary>{t("banner.errorDetails")}</summary>
          <p lang="en">{errorDetails}</p>
        </details>
      )}
    </section>
  );
}
