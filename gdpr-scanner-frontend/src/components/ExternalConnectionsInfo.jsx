import { useTranslation } from "react-i18next";
import ResultInfoDialog from "./ResultInfoDialog";

export default function ExternalConnectionsInfo() {
  const { t, i18n } = useTranslation();
  const language = i18n.resolvedLanguage?.startsWith("sv") ? "SV" : "EN";

  return (
    <ResultInfoDialog label={t("external.help.button")} title={t("external.help.title")}>
      <p>{t("external.help.intro")}</p>
      <ul>
        {["purpose", "information", "consent", "transfers"].map(item => <li key={item}>{t("external.help." + item)}</li>)}
      </ul>
      <p>{t("external.help.scope")}</p>
      <p>{t("external.reviewScope")}</p>
      <p className="policy-help-sources">
        <a href={"https://eur-lex.europa.eu/legal-content/" + language + "/TXT/?uri=CELEX%3A32016R0679"}
          target="_blank" rel="noopener noreferrer">{t("external.help.law")}</a>
        <a href="https://pts.se/internet-och-telefoni/kakor-cookies"
          target="_blank" rel="noopener noreferrer">{t("external.help.guidance")}</a>
      </p>
    </ResultInfoDialog>
  );
}
