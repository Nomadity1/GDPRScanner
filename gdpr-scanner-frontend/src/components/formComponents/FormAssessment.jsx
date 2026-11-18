import { useTranslation } from "react-i18next";

// Shows the findings that apply to one form, matched through their evidence IDs.
// FORM-001 is skipped because the detection badge already states that a form exists.
export default function FormAssessment({ form, findings = [] }) {
  const { t, i18n } = useTranslation();
  const fields = form.fieldObservations ?? [];
  const ownIds = new Set([form.formId, ...fields.map((field) => field.formFieldId)]);

  const items = findings
    .filter((finding) => finding.ruleId !== "FORM-001")
    .map((finding) => ({
      finding,
      matchedFields: fields.filter((field) =>
        finding.evidence?.some((evidence) => evidence.observationId === field.formFieldId)),
      isOwn: finding.evidence?.some((evidence) => ownIds.has(evidence.observationId)),
    }))
    .filter((item) => item.isOwn);

  if (items.length === 0) return <span className="form-muted">–</span>;

  return (
    <ul className="form-assessment">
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
