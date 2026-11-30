import { useTranslation } from "react-i18next";

function safeHttpUrl(value) {
  try {
    const url = new URL(value);
    return ["http:", "https:"].includes(url.protocol) ? url.href : null;
  } catch {
    return null;
  }
}

// Shows the findings that apply to one form, matched through their evidence IDs.
// FORM-001 is skipped because the detection badge already states that a form exists.
export default function FormAssessment({ form, findings = [], includePrivacy = true }) {
  const { t, i18n } = useTranslation();
  const fields = form.fieldObservations ?? [];
  const ownIds = new Set([form.formId, ...fields.map((field) => field.formFieldId)]);

  const items = findings
    .filter((finding) => finding.ruleId !== "FORM-001"
      && !(form.privacyInformationCheckCompleted === true
        && ["FORM-002", "FORM-003"].includes(finding.ruleId)))
    .map((finding) => ({
      finding,
      matchedFields: fields.filter((field) =>
        finding.evidence?.some((evidence) => evidence.observationId === field.formFieldId)),
      isOwn: finding.evidence?.some((evidence) => ownIds.has(evidence.observationId)),
    }))
    .filter((item) => item.isOwn);

  const privacyState = form.privacyInformationCheckCompleted !== true
    ? "notChecked"
    : form.associationIsUnclear
      ? "unclear"
      : form.privacyLinkFound || form.privacyTextFound
        ? "found"
        : "missing";
  const privacyUrl = safeHttpUrl(form.privacyInformationUrl);

  if ((form.isStandalone || !includePrivacy) && items.length === 0) {
    return <span className="form-muted">{t("forms.assessment.noFurtherAssessment")}</span>;
  }

  return (
    <ul className="form-assessment">
      {includePrivacy && !form.isStandalone && (
        <li data-type={privacyState === "missing" ? "PotentialIssue" : privacyState === "unclear" ? "ManualReviewRequired" : "Observed"}>
          {t(`forms.privacy.${privacyState}`)}
          {form.privacyInformationCheckCompleted === true && (form.privacyInformationExcerpt || privacyUrl) && (
            <details>
              <summary>{t("forms.privacy.evidence")}</summary>
              {form.privacyInformationExcerpt && <blockquote>{form.privacyInformationExcerpt}</blockquote>}
              {privacyUrl && <a href={privacyUrl} target="_blank" rel="noopener noreferrer">{t("forms.privacy.openLink")}</a>}
            </details>
          )}
        </li>
      )}
      {items.map(({ finding, matchedFields }) => {
        const categories = [...new Set(matchedFields.map((field) => field.category))]
          .map((category) => t(`forms.category.${category}`, { defaultValue: t("forms.category.Unknown") }));
        const text = finding.ruleId === "FORM-005"
          ? t("forms.assessment.FORM-005", {
            count: matchedFields.length,
            categories: new Intl.ListFormat(i18n.resolvedLanguage).format(categories),
          })
          : t(`policy.finding.${finding.ruleId}.title`, { defaultValue: finding.title });

        return (
          <li key={finding.id} data-type={finding.type}>{text}</li>
        );
      })}
    </ul>
  );
}
