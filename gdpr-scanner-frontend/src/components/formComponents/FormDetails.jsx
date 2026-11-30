import { Fragment } from "react";
import { useTranslation } from "react-i18next";
import { safeFormUrl } from "./formPresentation";

// Raw form metadata is supporting evidence, not the main result.
export default function FormDetails({ form }) {
  const { t } = useTranslation();
  const metadata = [["method", form.method], ["action", form.action], ["page", form.pageUrl], ["frame", form.frameUrl]]
    .filter(([, value]) => value);
  const identity = form.identification;
  const identification = identity ? [
    ["observedName", identity.name],
    ["nameSource", identity.nameSource && t("forms.identity.source." + identity.nameSource, { defaultValue: t("forms.fields.unknown") })],
    ["function", identity.purpose && t("forms.purpose." + identity.purpose, { defaultValue: t("forms.identity.unknownPurpose") })],
    ["purposeSource", identity.purposeSource && t("forms.identity.source." + identity.purposeSource, { defaultValue: t("forms.fields.unknown") })],
    ["evidence", identity.evidence],
  ].filter(([, value]) => value) : [];

  return (
    <>
      {identification.length > 0 && <section className="form-identification-evidence">
        <h5>{t("forms.identity.evidenceTitle")}</h5>
        <p className="form-muted">{t("forms.identity.explanation")}</p>
        <dl className="form-metadata">
          {identification.map(([key, value]) => <Fragment key={key}>
            <dt>{t("forms.identity." + key)}</dt><dd>{value}</dd>
          </Fragment>)}
        </dl>
      </section>}
      <dl className="form-metadata">
        {metadata.map(([key, value]) => <Fragment key={key}>
          <dt>{t("forms.metadata." + key)}</dt>
          <dd>{key !== "method" && safeFormUrl(value)
            ? <a href={safeFormUrl(value)} target="_blank" rel="noopener noreferrer">{value}</a>
            : value}</dd>
        </Fragment>)}
      </dl>
    </>
  );
}
