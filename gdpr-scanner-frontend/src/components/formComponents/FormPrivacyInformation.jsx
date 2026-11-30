import { useTranslation } from "react-i18next";
import { formPrivacyState, safeFormUrl } from "./formPresentation";

export default function FormPrivacyInformation({ form }) {
  const { t } = useTranslation();
  const state = formPrivacyState(form);
  const url = safeFormUrl(form.privacyInformationUrl);
  return (
    <section className="form-privacy" aria-label={t("forms.table.privacy")}>
      <h4>{t("forms.table.privacy")}</h4>
      {form.isEmbedded && form.privacyInformationCheckCompleted === true && <p className="form-muted">{t("forms.externalServices.embeddedPrivacyScope")}</p>}
      <p>{t(form.isEmbedded && state === "notChecked" ? "forms.externalServices.privacyScope" : "forms.privacy." + state)}</p>
      {state === "unclear" && <p>{t("forms.privacy.reviewAssociation")}</p>}
      {form.privacyInformationCheckCompleted === true && (form.privacyInformationExcerpt || url) && (
        <details className="form-evidence">
          <summary>{t("forms.privacy.evidence")}</summary>
          {form.privacyInformationExcerpt && <blockquote>{form.privacyInformationExcerpt}</blockquote>}
          {url && <a href={url} target="_blank" rel="noopener noreferrer">{t("forms.privacy.openLink")}</a>}
        </details>
      )}
    </section>
  );
}
