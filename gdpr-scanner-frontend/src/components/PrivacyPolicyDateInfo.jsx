import { useTranslation } from "react-i18next";
import ResultInfoDialog from "./ResultInfoDialog";

export default function PrivacyPolicyDateInfo() {
  const { t, i18n } = useTranslation();
  const language = i18n.resolvedLanguage?.startsWith("sv") ? "SV" : "EN";

  return (
    <ResultInfoDialog label={t("policy.date.help.button")} title={t("policy.date.help.title")}>
      <p>{t("policy.date.help.intro")}</p>
      <p>{t("policy.date.help.legal")}</p>
      <p>{t("policy.date.help.interpretation")}</p>
      <p className="policy-help-sources">
        <a href="https://www.imy.se/vanliga-fragor-och-svar/vad-ska-en-integritetspolicy-innehalla/"
          target="_blank" rel="noopener noreferrer">{t("policy.date.help.guidance")}</a>
        <a href={"https://eur-lex.europa.eu/legal-content/" + language + "/TXT/?uri=CELEX%3A32016R0679"}
          target="_blank" rel="noopener noreferrer">{t("policy.date.help.law")}</a>
      </p>
    </ResultInfoDialog>
  );
}
