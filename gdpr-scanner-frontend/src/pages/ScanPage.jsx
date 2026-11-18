// Page component for initiating and displaying GDPR scans
// - handles user interactions for starting a scan
// - keeps track of the UI scan state: frontend scanId and error
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { changeReportLanguage } from "../i18n";
import ScanForm from "../components/ScanForm";
import { startScan } from "../api/scanApi";
import "./ScanPage.css";
import "../components/ResultGroups.css";
import ScanStatus from "../components/ScanStatus";
import PrivacyPolicyResultLoader from "../components/PrivacyPolicyResultLoader";
import TrackingOverview from "../components/TrackingOverview";
import FormObservationsLoader from "../components/formComponents/FormObservationsLoader";

export default function ScanPage() {
  const { t, i18n } = useTranslation();
  const [url, setUrl] = useState("");
  const [isStarting, setIsStarting] = useState(false);
  const [scanId, setScanId] = useState(null);
  const [error, setError] = useState(null);

  // Helper function to validate URLs
  // Function for URL validation
  function isValidUrl(value) {
    try {
      const url = new URL(value);

      return url.protocol === "http:" || url.protocol === "https:";
    } catch {
      return false;
    }
  }

  async function handleStartScan() {
    setError(null);
    setScanId(null);

    // Validate the URL before starting the scan
    if (!isValidUrl(url)) {
      setError({ key: "scan.invalidUrl" });
      return;
    }

    // Start the scan process
    setIsStarting(true);

    // Error handling for starting the scan
    try {
      const result = await startScan(url);

      setScanId(result.scanId);
    } catch (error) {
      setError({ message: error.message });
    } finally {
      setIsStarting(false);
    }
  }

  // User-visible scan information and error messages
  return (
    <>
      <section className="scan-page-main">
        <div className="scan-page-content">
          <header className="scan-page-title">
            <h1>GDPR Scanner</h1>
            <label className="report-language">
              <span>{t("language.label")}</span>
              <select
                value={i18n.resolvedLanguage ?? "en"}
                onChange={(event) => changeReportLanguage(event.target.value)}
              >
                <option value="en" lang="en">
                  English
                </option>
                <option value="sv" lang="sv">
                  Svenska
                </option>
              </select>
            </label>
          </header>
          <p className="scan-page-intro">{t("scan.intro")}</p>
          <div className="scan-page-main__scan-pageform">
            <label htmlFor="website-url">{t("scan.address")}</label>
            <ScanForm
              url={url}
              setUrl={setUrl}
              onStartScan={handleStartScan}
              isStarting={isStarting}
            />
            {error && <p>{error.key ? t(error.key) : error.message}</p>}

            {scanId && (
              <div className="scan-reference">
                <p>{t("scan.started")}</p>
                <p>{t("scan.id", { id: scanId })}</p>
              </div>
            )}
          </div>

          {/* Display live status and load the result after scan completion. */}
          {scanId && (
            <ScanStatus key={scanId} scanId={scanId}>
              <PrivacyPolicyResultLoader scanId={scanId} />
              <TrackingOverview scanId={scanId} />
              {/* Återställ vid behov (och importera ObservationResultsLoader):
                  <ObservationResultsLoader scanId={scanId} kind="cookies" />
                  <ObservationResultsLoader scanId={scanId} kind="network" /> */}
              <FormObservationsLoader scanId={scanId} />
            </ScanStatus>
          )}

          <p className="scan-page-assist">{t("scan.access")}</p>
          <p className="scan-page-assist">{t("scan.preliminary")}</p>
          <p className="scan-page-assist">{t("scan.retention")}</p>
        </div>
      </section>
    </>
  );
}
