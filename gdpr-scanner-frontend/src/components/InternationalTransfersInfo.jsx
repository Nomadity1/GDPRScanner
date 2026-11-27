import { useTranslation } from "react-i18next";
import ResultInfoDialog from "./ResultInfoDialog";

export default function InternationalTransfersInfo() {
  const { t, i18n } = useTranslation();
  const language = i18n.resolvedLanguage?.startsWith("sv") ? "SV" : "EN";

  return (
    <ResultInfoDialog label={t("policy.transfer.help.button")} title={t("policy.transfer.help.title")}>
      <p>{t("policy.transfer.help.intro")}</p>
      <p>{t("policy.transfer.help.identified")}</p>
      <p>{t("policy.transfer.help.needsAssessment")}</p>
      <p>{t("policy.transfer.help.legal")}</p>
      <p className="policy-help-sources">
        <a href="https://www.imy.se/verksamhet/dataskydd/det-har-galler-enligt-gdpr/overforing-till-tredje-land"
          target="_blank" rel="noopener noreferrer">{t("policy.transfer.help.guidance")}</a>
        <a href={"https://eur-lex.europa.eu/legal-content/" + language + "/TXT/?uri=CELEX%3A32016R0679"}
          target="_blank" rel="noopener noreferrer">{t("policy.transfer.help.law")}</a>
      </p>
    </ResultInfoDialog>
  );
}
