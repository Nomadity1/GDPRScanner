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

function EvidenceLink({ pageUrl }) {
  const { t } = useTranslation();

  if (!isSafeUrl(pageUrl)) return null;

  return (
    <a href={pageUrl} target="_blank" rel="noopener noreferrer" title={pageUrl}>
      {t("forms.openEvidence")}
      <span aria-hidden="true"> ↗</span>
    </a>
  );
}

export default function FormObservations({ observations = [], findings = [] }) {
  const { t } = useTranslation();

  if (observations.length === 0) return <p>{t("forms.empty")}</p>;

  const forms = observations.filter((observation) => !observation.isStandalone);
  const standalone = observations.filter(
    (observation) => observation.isStandalone,
  );

  return (
    <>
      <div>
        <h3 className="form-details-title">{t("forms.details.title")}</h3>
      </div>
      {forms.length > 0 && (
        <div className="consent-table-frame">
          <table
            className="consent-table form-table"
            aria-label={t("forms.title")}
          >
            <thead>
              <tr>
                <th scope="col">{t("forms.table.form")}</th>
                <th scope="col">{t("forms.formfield.title")}</th>
                <th scope="col">{t("forms.table.assessment")}</th>
                <th scope="col">{t("forms.table.evidence")}</th>
              </tr>
            </thead>
            <tbody>
              {forms.map((form, index) => (
                <tr key={form.formId}>
                  <th scope="row">
                    <FormDetails form={form} number={index + 1} />
                  </th>
                  <td>
                    <FormFields fields={form.fieldObservations} />
                  </td>
                  <td>
                    <FormAssessment form={form} findings={findings} />
                  </td>
                  <td>
                    <EvidenceLink pageUrl={form.pageUrl} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {standalone.length > 0 && (
        <section
          className="standalone-fields"
          aria-label={t("forms.standaloneFields")}
        >
          <div className="consent-table-frame">
            <table
              className="consent-table standalone-fields-table"
              aria-label={t("forms.standaloneFields")}
            >
              <thead>
                <tr>
                  <th scope="col">{t("forms.standaloneFields")}</th>
                  <th scope="col">{t("forms.table.assessment")}</th>
                  <th scope="col">{t("forms.table.evidence")}</th>
                </tr>
              </thead>
              <tbody>
                {standalone.map((observation) => (
                  <tr key={observation.formId}>
                    <td>
                      <FormFields fields={observation.fieldObservations} />
                    </td>
                    <td>
                      <FormAssessment form={observation} findings={findings} />
                    </td>
                    <td>
                      <EvidenceLink pageUrl={observation.pageUrl} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      )}
    </>
  );
}
