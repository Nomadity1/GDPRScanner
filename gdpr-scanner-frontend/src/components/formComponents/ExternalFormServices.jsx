import { Fragment, useId, useState } from "react";
import { useTranslation } from "react-i18next";
import { formDisplayName, safeFormUrl } from "./formPresentation";
import { serviceForms, serviceInspection, externalFormPurposes, groupExternalFormServices, groupExternalFormRoutes } from "./externalFormServicesPresentation";

function FormDestination({ destination, forms, number, onShowForm }) {
  const { t } = useTranslation();
  const observations = destination.observations;
  const name = observations.find(booking => booking.label)?.label || t("forms.externalServices.destination", { number });
  const related = serviceForms(destination, forms);
  const inspection = serviceInspection(destination, forms);
  const sources = [...new Set(observations.flatMap(booking => booking.sourcePageUrls?.length
    ? booking.sourcePageUrls : [booking.sourcePageUrl]).map(safeFormUrl).filter(Boolean))];
  const explanation = inspection === "CurrentStep" ? "CurrentStep" : inspection === "FieldsRead" ? "FieldsRead"
    : observations.some(booking => booking.kind === "Embedded")
      ? observations.some(booking => booking.inspectionStatus === "Unavailable") ? "Unavailable" : "NoFieldsRead"
      : destination.url ? observations.some(booking => booking.isExternal === true && booking.providerName) ? "ExternalLink" : "LinkOnly" : "InteractionRequired";

  return <div className="booking-destination">
    <h4>{name}</h4>
    <p className="form-muted">{externalFormPurposes(observations).map(purpose => t("forms.externalServices.purpose." + purpose)).join(" · ")}</p>
    <p>{t("forms.externalServices.explanation." + explanation)}</p>
    {destination.url && <a className="form-source-link" href={destination.url} target="_blank" rel="noopener noreferrer"
      aria-label={t("forms.externalServices.openDestination", { name })}>{t("forms.externalServices.open")} ↗</a>}
    {sources.map((source, index) => <a key={source} className="form-source-link" href={source} target="_blank" rel="noopener noreferrer"
      aria-label={t("forms.externalServices.openSource", { number: index + 1, name })}>{t("forms.externalServices.source")} ↗</a>)}
    {related.length > 0 && <div className="booking-form-references">
      {related.map(form => {
        const name = formDisplayName(form, forms.indexOf(form) + 1, t);
        return <button key={form.formId} type="button" className="form-row-toggle" onClick={() => onShowForm?.(form.formId)}>
          <span className="form-chevron" aria-hidden="true">▸</span><span>{t("forms.externalServices.showForm", { name })}</span>
        </button>;
      })}
    </div>}
    <details className="form-technical">
      <summary>{t("forms.externalServices.evidence")}</summary>
      {observations.map(booking => <dl className="form-metadata" key={booking.id}>
        <dt>{t("forms.externalServices.observedElement")}</dt><dd>{t("forms.externalServices.kind." + (["Link", "Embedded", "Control"].includes(booking.kind) ? booking.kind : "Control"))}</dd>
        {booking.label && <><dt>{t("forms.externalServices.observedText")}</dt><dd>{booking.label}</dd></>}
        {booking.targetUrl && <><dt>{t("forms.externalServices.target")}</dt><dd>{booking.targetUrl}</dd></>}
        {booking.elementTag && <><dt>{t("forms.externalServices.elementTag")}</dt><dd>{booking.elementTag}</dd></>}
        {booking.elementRole && <><dt>{t("forms.externalServices.elementRole")}</dt><dd>{booking.elementRole}</dd></>}
        {booking.targetSource && <><dt>{t("forms.externalServices.targetSource")}</dt><dd>{booking.targetSource}</dd></>}
        {booking.purposeSource && <><dt>{t("forms.externalServices.purposeSource")}</dt><dd>{t("forms.externalServices.purposeSource." + booking.purposeSource, { defaultValue: booking.purposeSource })}</dd></>}
      </dl>)}
    </details>
  </div>;
}

// Services are summarized once. Actual forms stay in the shared forms overview.
export default function ExternalFormServices({ observations = [], forms = [], onShowForm }) {
  const { t, i18n } = useTranslation();
  const [selected, setSelected] = useState(null);
  const detailId = useId();
  const { services, unresolved, otherRoutes } = groupExternalFormServices(observations, forms);

  return <>
    <p className="form-muted">{t("forms.externalServices.intro")}</p>
    {services.length === 0 ? <p>{t("forms.externalServices.empty")}</p> : <div className="consent-table-frame form-overview-frame">
      <table className="consent-table booking-table" aria-label={t("forms.cards.externalServices")}>
        <thead><tr>
          <th scope="col">{t("forms.externalServices.table.provider")}</th>
          <th scope="col" aria-label={t("forms.externalServices.table.purpose")} title={t("forms.externalServices.table.purpose")}>
            <span className="form-table-label-full">{t("forms.externalServices.table.purpose")}</span>
            <span className="form-table-label-short">{t("forms.externalServices.table.purposeShort")}</span>
          </th>
          <th scope="col" aria-label={t("forms.externalServices.table.inspection")} title={t("forms.externalServices.table.inspection")}>
            <span className="form-table-label-full">{t("forms.externalServices.table.inspection")}</span>
            <span className="form-table-label-short">{t("forms.externalServices.table.inspectionShort")}</span>
          </th>
        </tr></thead>
        <tbody>{services.map((service, index) => {
          const open = selected === service.key;
          const id = detailId + "-" + index;
          return <Fragment key={service.key}>
            <tr data-selected={open || undefined}>
              <th scope="row">
                <button type="button" className="form-row-toggle" aria-expanded={open}
                  aria-controls={open ? id : undefined} onClick={() => setSelected(open ? null : service.key)}>
                  <span className="form-chevron" aria-hidden="true">{open ? "▾" : "▸"}</span>
                  <span>{service.provider}</span>
                </button>
                {service.destinations.length > 1 && <small className="form-identity-purpose">{t("forms.externalServices.destinations", { count: service.destinations.length })}</small>}
              </th>
              <td>{new Intl.ListFormat(i18n.resolvedLanguage).format(service.purposes.map(purpose => t("forms.externalServices.purpose." + purpose)))}</td>
              <td>{t("forms.externalServices.inspection." + service.inspection)}</td>
            </tr>
            {open && <tr className="form-expanded-row"><td colSpan={3}>
              <section id={id} className="booking-detail" aria-label={service.provider}>
                {service.destinations.map((destination, number) => <FormDestination key={destination.url}
                  destination={destination} forms={forms} number={number + 1} onShowForm={onShowForm} />)}
              </section>
            </td></tr>}
          </Fragment>;
        })}</tbody>
      </table>
    </div>}
    {unresolved.length > 0 && <details className="booking-routes">
      <summary>{t("forms.externalServices.unresolved")}</summary>
      <p className="form-muted">{t("forms.externalServices.unresolvedExplanation")}</p>
      {groupExternalFormRoutes(unresolved).map((destination, number) => <FormDestination key={destination.observations[0].id}
        destination={destination} forms={forms} number={number + 1} onShowForm={onShowForm} />)}
    </details>}
    {otherRoutes.length > 0 && <details className="booking-routes">
      <summary>{t("forms.externalServices.otherRoutes")}</summary>
      <p className="form-muted">{t("forms.externalServices.otherRoutesExplanation")}</p>
      {groupExternalFormRoutes(otherRoutes).map((destination, number) => <FormDestination key={destination.url}
        destination={destination} forms={forms} number={number + 1} onShowForm={onShowForm} />)}
    </details>}
  </>;
}
