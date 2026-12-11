import { Fragment, useId, useState } from "react";
import { useTranslation } from "react-i18next";
import ResultSummaryCards from "../ResultSummaryCards";
import FormDetails from "./FormDetails";
import ExternalFormServices from "./ExternalFormServices";
import { groupExternalFormServices, serviceProvidersForForm } from "./externalFormServicesPresentation";
import FormFields from "./FormFields";
import FormAssessment from "./FormAssessment";
import FormPrivacyInformation from "./FormPrivacyInformation";
import { formDisplayName, formPurposeHint, formPrivacyState, personalFieldCategories, safeFormUrl } from "./formPresentation";

function FormPanel({ form, number, findings }) {
  const { t, i18n } = useTranslation();
  const entries = (form.fieldObservations ?? []).map(field => ({ field, form, number }));
  const categories = [...new Set(entries.map(({ field }) => field.category))]
    .filter(category => personalFieldCategories.includes(category))
    .map(category => t("forms.category." + category));
  const url = safeFormUrl(form.pageUrl);
  const ownIds = new Set([form.formId, ...entries.map(({ field }) => field.formFieldId)]);
  const otherFindings = findings.filter(finding => finding.ruleId !== "FORM-001"
    && !(form.privacyInformationCheckCompleted === true && ["FORM-002", "FORM-003"].includes(finding.ruleId))
    && finding.evidence?.some(evidence => ownIds.has(evidence.observationId)));

  return (
    <div className="form-panel-details">
      <h4>{t("forms.fields.identified")}</h4>
      {categories.length > 0 && <p className="form-data-summary">{t("forms.fields.possibleData", {
        categories: new Intl.ListFormat(i18n.resolvedLanguage).format(categories),
      })}</p>}
      <FormFields entries={entries} />
      <FormPrivacyInformation form={form} />
      {url && <a className="form-source-link" href={url} target="_blank" rel="noopener noreferrer">{t("forms.openFormPage")} ↗</a>}
      <details className="form-technical">
        <summary>{t("forms.technical")}</summary>
        <FormDetails form={form} />
        {otherFindings.length > 0 && <>
          <h5>{t("forms.ruleObservations")}</h5>
          <FormAssessment form={form} findings={otherFindings} includePrivacy={false} />
        </>}
      </details>
    </div>
  );
}

export default function FormObservations({ observations = [], findings = [], externalServices = [] }) {
  const { t } = useTranslation();
  const [view, setView] = useState(() => !observations.some(form => !form.isStandalone) && externalServices.length > 0 ? "externalServices" : "forms");
  const [selection, setSelection] = useState(null);
  const panelId = useId();
  const headingId = useId();
  const formId = useId();
  const forms = observations.filter(observation => !observation.isStandalone);
  const standalone = observations.filter(observation => observation.isStandalone);
  const entries = forms.flatMap((form, index) =>
    (form.fieldObservations ?? []).map(field => ({ field, form, number: index + 1 })));
  const standaloneEntries = standalone.flatMap(form =>
    (form.fieldObservations ?? []).map(field => ({ field, form })));
  const counts = { forms: forms.length, fields: entries.length, standalone: standaloneEntries.length, externalServices: groupExternalFormServices(externalServices, forms).services.length };
  const fallback = [...forms, ...externalServices].find(form => form.languageFallbackFrom && form.pageLanguage
    && form.languageFallbackFrom !== form.pageLanguage);
  const items = ["forms", "fields", "standalone", "externalServices"].map(key => ({
    key, label: t("forms.cards." + key), count: counts[key],
    accessibleLabel: t("forms.cards.show", { view: t("forms.cards." + key), count: counts[key] }),
    description: t("forms.cards.help." + key),
  }));
  const hiddenCount = standaloneEntries.filter(({ field }) => field.fieldType?.toLowerCase() === "hidden").length;
  const searchCount = standaloneEntries.filter(({ field }) => field.fieldType?.toLowerCase() === "search").length;

  function selectView(next) {
    setView(next);
    setSelection(null);
  }

  return (
    <div className="form-results">
      <p className="form-muted form-results-intro">{t("forms.overview.intro")}</p>
      {fallback && <p className="form-muted" role="note">{t("forms.language.fallback", {
        preferred: t("forms.language." + fallback.languageFallbackFrom),
        actual: t("forms.language." + fallback.pageLanguage),
      })}</p>}
      <ResultSummaryCards items={items} selected={view} onSelect={selectView}
        panelId={panelId} headingId={headingId} label={t("forms.cards.label")} className="form-summary-cards" />
      {view && <section id={panelId} className="external-view-panel form-view-panel" aria-labelledby={headingId}>
        {view === "forms" ? forms.length === 0 ? <p>{t("forms.empty")}</p> : (
          <div className="consent-table-frame form-overview-frame">
            <table className="consent-table form-overview-table" aria-label={t("forms.identified")}>
              <thead><tr>
                <th scope="col">{t("forms.table.form")}</th>
                <th scope="col">{t("forms.table.fields")}</th>
                <th scope="col" title={t("forms.table.privacy")}>
                  <span className="form-table-label-full">{t("forms.table.privacy")}</span>
                  <span className="form-table-label-short">{t("forms.table.privacyShort")}</span>
                </th>
              </tr></thead>
              <tbody>
                {forms.map((form, index) => {
                  const open = selection === form.formId;
                  const detailId = formId + "-" + index;
                  const state = formPrivacyState(form);
                  const name = formDisplayName(form, index + 1, t);
                  const purposeHint = formPurposeHint(form, t);
                  const numbered = t("forms.numbered", { number: index + 1 });
                  return (
                    <Fragment key={form.formId}>
                      <tr data-selected={open || undefined}>
                        <th scope="row">
                          <button type="button" className="form-row-toggle"
                            aria-label={name !== numbered ? t("forms.identity.toggle", { name, number: index + 1 }) : undefined}
                            aria-expanded={open} aria-controls={open ? detailId : undefined}
                            onClick={() => setSelection(open ? null : form.formId)}>
                            <span aria-hidden="true" className="form-chevron">{open ? "▾" : "▸"}</span>
                            <span>{name}</span>
                          </button>
                          {name !== numbered && <small className="form-identity-number">{numbered}</small>}
                          {purposeHint && <small className="form-identity-purpose">{purposeHint}</small>}
                          {form.isEmbedded && <small className="form-identity-purpose">{serviceProvidersForForm(form, externalServices).length > 0
                            ? t("forms.externalServices.externalEmbeddedForm", { provider: serviceProvidersForForm(form, externalServices).join(", ") })
                            : t("forms.externalServices.embeddedForm")}</small>}
                        </th>
                        <td>{form.fieldObservations?.length ?? 0}</td>
                        <td><span className="form-privacy-status" data-state={state}>{t("forms.privacy.short." + state)}</span></td>
                      </tr>
                      {open && <tr className="form-expanded-row">
                        <td colSpan={3}>
                          <section id={detailId} aria-label={t("forms.detailsFor", { number: index + 1 })}>
                            <FormPanel form={form} number={index + 1} findings={findings} />
                          </section>
                        </td>
                      </tr>}
                    </Fragment>
                  );
                })}
              </tbody>
            </table>
          </div>
        ) : view === "fields" ? <FormFields key="fields" entries={entries} showForm /> : view === "externalServices" ? (
          <ExternalFormServices observations={externalServices} forms={forms} onShowForm={id => { setView("forms"); setSelection(id); }} />
        ) : (
          <>
            <p className="form-standalone-note">{t("forms.standalone.explanation")}</p>
            {(hiddenCount > 0 || searchCount > 0) && <ul className="form-type-summary" aria-label={t("forms.standalone.types")}>
              {hiddenCount > 0 && <li>{t("forms.standalone.hidden", { count: hiddenCount })}</li>}
              {searchCount > 0 && <li>{t("forms.standalone.search", { count: searchCount })}</li>}
            </ul>}
            <FormFields key="standalone" entries={standaloneEntries} />
          </>
        )}
      </section>}
    </div>
  );
}
