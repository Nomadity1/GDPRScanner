import { useTranslation } from "react-i18next";
import FormDetails from "./FormDetails";
import FormFields from "./FormFields";
import FormAssessment from "./FormAssessment";

// Only allow HTTP and HTTPS evidence links.
function isSafeUrl(value) {
  try {
    const url = new URL(value);
    return url.protocol === "https:" || url.protocol === "http:";
  } catch {
    return false;
  }
}

// One row per form: the form, its identified fields, and the page where it was found.
export default function FormObservations({ observations = [], findings = [] }) {
  const { t } = useTranslation();

  if (observations.length === 0) return <p>{t("forms.empty")}</p>;

  return (
    <div className="consent-table-frame">
      <table className="consent-table form-table">
        <thead>
          <tr>
            <th scope="col">{t("forms.table.form")}</th>
            <th scope="col">{t("forms.table.fields")}</th>
            <th scope="col">{t("forms.table.assessment")}</th>
            <th scope="col">{t("forms.table.evidence")}</th>
          </tr>
        </thead>
        <tbody>
          {observations.map((form, index) => (
            <tr key={form.formId}>
              <th scope="row"><FormDetails form={form} number={index + 1} /></th>
              <td><FormFields fields={form.fieldObservations} /></td>
              <td><FormAssessment form={form} findings={findings} /></td>
              <td>
                {isSafeUrl(form.pageUrl) && (
                  <a href={form.pageUrl} target="_blank" rel="noopener noreferrer" title={form.pageUrl}>
                    {t("forms.openEvidence")}<span aria-hidden="true"> ↗</span>
                  </a>
                )}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
