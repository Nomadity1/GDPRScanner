import { useTranslation } from "react-i18next";
import ResultInfoDialog from "./ResultInfoDialog";

export default function FormInfo() {
  const { t, i18n } = useTranslation();
  const language = i18n.resolvedLanguage?.startsWith("sv") ? "SV" : "EN";

  return (
    <ResultInfoDialog label={t("forms.help.button")} title={t("forms.help.title")}>
      <p>{t("forms.help.intro")}</p>
      <ul>
        {["purpose", "minimisation", "information", "legalBasis"].map(item => <li key={item}>{t("forms.help." + item)}</li>)}
      </ul>
      <p>{t("forms.help.scope")}</p>
      <p className="policy-help-sources">
        <a href={"https://eur-lex.europa.eu/legal-content/" + language + "/TXT/?uri=CELEX%3A32016R0679"}
          target="_blank" rel="noopener noreferrer">{t("forms.help.law")}</a>
        <a href="https://www.imy.se/verksamhet/dataskydd/det-har-galler-enligt-gdpr/grundlaggande-principer"
          target="_blank" rel="noopener noreferrer">{t("forms.help.guidance")}</a>
      </p>
    </ResultInfoDialog>
  );
}
