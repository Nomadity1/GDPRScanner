import FindingsList from "./FindingsList";
import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import { getPrivacyPolicyResult } from "../api/scanApi";
import PrivacyPolicyResult from "./PrivacyPolicyResult";

// Loads the privacy-policy result for a scan.
// Cancels obsolete requests and ignores responses from previous scans.
export default function PrivacyPolicyResultLoader({ scanId }) {
  const { t } = useTranslation();
  const [snapshot, setSnapshot] = useState(null);

  useEffect(() => {
    if (!scanId) return;

    const controller = new AbortController();
    let isActive = true;

    async function loadResult() {
      try {
        const result = await getPrivacyPolicyResult(scanId, controller.signal);

        if (isActive) {
          setSnapshot({ scanId, result, error: null });
        }
      } catch (error) {
        // Ignore cancellation when leaving the page or changing scans.
        if (!isActive || controller.signal.aborted) return;

        setSnapshot({
          scanId,
          result: null,
          error: error instanceof Error && error.message === "The scan could not be found."
            ? "policy.scanNotFound"
            : "policy.loadError",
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

  // Never display a previous scan's result while loading a new one.
  const current = snapshot?.scanId === scanId ? snapshot : null;

  if (!current) {
    return <p role="status">{t("policy.loading")}</p>;
  }

  if (current.error) {
    return <p role="alert">{t(current.error)}</p>;
  }

  const findings = (current.result.findings ?? []).filter(
    finding => finding.ruleId !== "PRIVACY_POLICY_FOUND",
  );

  return (
    <>
      {/* Show the URL belonging to the fetched scan result. */}
      <header className="result-heading">
        <div>
          <h2>{t("policy.resultsHeading")}</h2>
          <p className="scan-summary">
            <strong>{t("policy.scannedUrl")}</strong> {current.result.scannedUrl}
          </p>
        </div>
      </header>

      {/* Keep privacy-policy evidence and its findings inside the same visual group. */}
      <section className="result-group" aria-label={t("policy.groupTitle")}>
        <header className="result-group-heading">
          <h2>{t("policy.groupTitle")}</h2>
        </header>
        <PrivacyPolicyResult policy={current.result.policy} />
        {findings.length > 0 && <FindingsList findings={findings} />}
      </section>
    </>
  );
}
