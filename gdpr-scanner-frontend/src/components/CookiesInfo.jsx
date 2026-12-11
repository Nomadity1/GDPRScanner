import { useTranslation } from "react-i18next";
import ResultInfoDialog from "./ResultInfoDialog";

export default function CookiesInfo() {
  const { t, i18n } = useTranslation();
  const language = i18n.resolvedLanguage?.startsWith("sv") ? "SV" : "EN";

  return (
    <ResultInfoDialog label={t("cookies.help.button")} title={t("cookies.help.title")}>
      <p>{t("cookies.help.intro")}</p>
      <ul>
        {["functions", "preferences", "analytics", "marketing"].map(item => (
          <li key={item}>{t("cookies.help." + item)}</li>
        ))}
      </ul>
      <p>{t("cookies.help.consent")}</p>
      <p>{t("cookies.help.gdpr")}</p>
      <p className="policy-help-sources">
        <a href="https://pts.se/internet-och-telefoni/kakor-cookies"
          target="_blank" rel="noopener noreferrer">{t("cookies.help.guidance")}</a>
        <a href={"https://eur-lex.europa.eu/legal-content/" + language + "/TXT/?uri=CELEX%3A32016R0679"}
          target="_blank" rel="noopener noreferrer">{t("cookies.help.law")}</a>
      </p>
    </ResultInfoDialog>
  );
}
