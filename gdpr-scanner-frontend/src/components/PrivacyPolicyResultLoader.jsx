import FindingsList from "./FindingsList";
import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import { getPrivacyPolicyResult } from "../api/scanApi";
import PrivacyPolicyResult from "./PrivacyPolicyResult";

// Loads the privacy-policy result for a scan.
// Cancels obsolete requests and ignores responses from previous scans.
export default function PrivacyPolicyResultLoader({ scanId, children }) {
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

  const formFindings = [];
  const policyFindings = [];
  for (const finding of current?.result?.findings ?? []) {
    if (finding.ruleId?.startsWith("FORM-")) {
      formFindings.push(finding);
    } else if (finding.ruleId !== "PRIVACY_POLICY_FOUND") {
      policyFindings.push(finding);
    }
  }

  return (
    <>
      {!current && <p role="status">{t("policy.loading")}</p>}
      {current?.error && <p role="alert">{t(current.error)}</p>}
      {current?.result && (
        <>
          <header className="result-heading">
            <div>
              <h2>{t("policy.resultsHeading")}</h2>
              <p className="scan-summary">
                <strong>{t("policy.scannedUrl")}</strong> {current.result.scannedUrl}
              </p>
            </div>
          </header>
          <section className="result-group" aria-label={t("policy.title")}>
            <PrivacyPolicyResult policy={current.result.policy} />
            {policyFindings.length > 0 && <FindingsList findings={policyFindings} />}
          </section>
        </>
      )}
      {children?.(formFindings)}
    </>
  );
}
