import { Fragment, useId, useState } from "react";
import { useTranslation } from "react-i18next";
import "./ConsentResult.css";
import PrivacyPolicyInfo from "./PrivacyPolicyInfo";
import PrivacyPolicyDateInfo from "./PrivacyPolicyDateInfo";
import InternationalTransfersInfo from "./InternationalTransfersInfo";

// Displays the privacy-policy detection result for a scan.
// Receives policy data through props; does not fetch data or perform analysis.
// Distinguishes between a detected link, no detected link, and a failed check.
// A detected policy does not confirm that its content is legally sufficient.
export default function PrivacyPolicyResult({ policy }) {
  const { t } = useTranslation();
  const analysisHeadingId = useId();
  const [openDetails, setOpenDetails] = useState({});

  // Old saved results may still contain NotFound. Present those neutrally too.
  function assessmentStatus(item) {
    return item.category === "InternationalTransfers" && item.status === "NotFound"
      ? "ManualReviewRequired" : item.status;
  }

  function assessmentLabel(item) {
    if (item.category === "InternationalTransfers") {
      if (item.status === "Found") return t("policy.assessment.identified");
      if (assessmentStatus(item) === "ManualReviewRequired") return t("policy.assessment.needsAssessment");
    }
    return t(`policy.assessment.${item.status}`, { defaultValue: item.status });
  }

  // Creates a browser text-fragment link for the evidence when possible.
  function evidenceUrl(text) {
    const baseUrl = policy.finalUrl || policy.policyUrl;
    if (!baseUrl || !text?.trim()) return null;

    let source;
    try {
      source = new URL(baseUrl);
    } catch {
      return null;
    }
    if (!["http:", "https:"].includes(source.protocol)) return null;

    // A text-fragment selector must fit inside one rendered text block.
    // Skip short list introductions (e.g. right to:) and use words from an actual list item instead.
    const lines = text.split(/\r?\n/).map((line) => line.trim().replace(/^[-•*]\s+/, ""));
    const line = lines.find((value) => value.split(/\s+/).length >= 3 && !value.endsWith(":"))
      || lines.find((value) => value && !value.endsWith(":"));
    if (!line) return null;
    const phrase = line.split(/\s+/).slice(0, 6).join(" ").replace(/[,:;.!?]+$/, "");
    if (!phrase) return null;

    // Replace an existing anchor and encode hyphens too: they have special meaning in text fragments.
    source.hash = "";
    return `${source.href}#:~:text=${encodeURIComponent(phrase).replace(/-/g, "%2D")}`;
  }

  const retrievalError = policy?.errorMessage?.trim();
  const retrievalErrorKeys = {
    "The privacy-policy page took too long to load.": "policy.retrieval.timeout",
    "The privacy-policy page could not be retrieved.": "policy.retrieval.unreachable",
    "A policy was detected, but its address is unavailable.": "policy.retrieval.addressUnavailable",
  };
  const retrievalErrorKey = Object.hasOwn(retrievalErrorKeys, retrievalError) ? retrievalErrorKeys[retrievalError] : null;
  const detectionMessage = policy
    ? t(`policy.detectionMessage.${policy.detectionStatus}`, { defaultValue: "" })
    : t("policy.unavailable");

  return (
    <section className="policy-card" aria-label={t("policy.resultLabel")}>
      <header className="consent-card-heading">
        <span className="consent-card-icon" aria-hidden="true"><span className="policy-document-icon" /></span>
        <h2>{t("policy.title")}</h2>
        <PrivacyPolicyInfo />
      </header>
      {policy && policy.detectionStatus !== "Found" && (
        <div className="policy-status">
          <span className="policy-badge" data-state={policy.detectionStatus}>
            {t(`policy.detection.${policy.detectionStatus}`, { defaultValue: t("policy.detection.unknown") })}
          </span>
        </div>
      )}

      {detectionMessage && <p>{detectionMessage}</p>}

      {/* Show the detected HTTP/HTTPS link in a new tab.
          noopener prevents the opened page from accessing this window;
          noreferrer prevents sending the referring page address. */}
      {policy?.detectionStatus === "Found" &&
        /^https?:\/\//i.test(policy.policyUrl ?? "") && (
          <div className="policy-link-box">
            <a
              href={policy.policyUrl}
              target="_blank"
              rel="noopener noreferrer"
            >
              {t("policy.open")}<span aria-hidden="true"> ↗</span>
            </a>
            <span className="policy-link-address">{policy.policyUrl}</span>
          </div>
        )}

      {/* Keep the detected link visible while explaining the retrieval failure. */}
      {policy?.detectionStatus === "Found" &&
        policy.retrievalStatus === "Failed" && (
          <p role="alert">
            {retrievalError && !retrievalErrorKey
              ? <span lang="en">{retrievalError}</span>
              : t(retrievalErrorKey ?? "policy.retrieval.failed")}
          </p>
        )}

      {/* Explain the limits of automated policy detection. */}
      {policy && <p>{t("policy.reviewNote")}</p>}

      {policy?.analysis?.length > 0 && (
        <section className="policy-analysis" aria-labelledby={analysisHeadingId}>
          <h3 id={analysisHeadingId}>{t("policy.analysis")}</h3>
          <p>{t("policy.excerptNote")}</p>
          <div className="consent-table-frame">
            <table className="consent-table" aria-labelledby={analysisHeadingId}>
              <thead>
                <tr>
                  <th scope="col">{t("banner.check")}</th>
                  <th scope="col">{t("banner.status")}</th>
                  <th scope="col">{t("policy.details")}</th>
                </tr>
              </thead>
              <tbody>
                {policy.analysis.map((item) => {
                  const status = assessmentStatus(item);
                  const showTransferNote = item.category === "InternationalTransfers";
                  const dateNotFound = item.category === "DateOrVersion" && status === "NotFound";
                  const sourceUrl = evidenceUrl(item.evidenceText);
                  const hasDetails = Boolean(item.evidenceText || showTransferNote);
                  const isOpen = openDetails[item.category] === true;
                  const detailsId = `${analysisHeadingId}-${item.category}`;

                  return (
                    <Fragment key={item.category}>
                      <tr>
                        <th scope="row">
                          <span className="policy-category-label">
                            <span>{t(`policy.category.${item.category}`, { defaultValue: item.category })}</span>
                            {showTransferNote && <InternationalTransfersInfo />}
                            {item.category === "DateOrVersion" && <PrivacyPolicyDateInfo />}
                          </span>
                        </th>
                        <td>
                          <span className="consent-table-status" data-status={status} data-category={item.category}>
                            {(status === "Found" || status === "NotFound") && !dateNotFound && (
                              <span className="consent-control-icon" aria-hidden="true">
                                {status === "Found" ? "✓" : "✕"}
                              </span>
                            )}
                            {assessmentLabel(item)}
                          </span>
                        </td>
                        <td>
                          {hasDetails && (
                            <button
                              type="button"
                              className="policy-details-toggle"
                              aria-expanded={isOpen}
                              aria-controls={detailsId}
                              onClick={() => setOpenDetails(previous => ({
                                ...previous,
                                [item.category]: !previous[item.category],
                              }))}
                            >
                              <span aria-hidden="true">{isOpen ? "▾" : "▸"}</span>
                              {t(isOpen ? "policy.hideDetails" : "policy.showDetails")}
                            </button>
                          )}
                        </td>
                      </tr>
                      {hasDetails && (
                        <tr id={detailsId} hidden={!isOpen}>
                          <td colSpan={3} className="policy-analysis-details">
                            {showTransferNote && (
                              <p>{t(item.status === "Found" ? "policy.transfer.identified" : "policy.transfer.needsAssessment")}</p>
                            )}
                            {item.evidenceText && <blockquote>{item.evidenceText}</blockquote>}
                            {sourceUrl && (
                              <a href={sourceUrl} target="_blank" rel="noopener noreferrer">
                                {t("policy.openEvidence")}
                              </a>
                            )}
                          </td>
                        </tr>
                      )}
                    </Fragment>
                  );
                })}
              </tbody>
            </table>
          </div>
        </section>
      )}
    </section>
  );
}
