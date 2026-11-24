import { useTranslation } from "react-i18next";
import ResultInfoDialog from "./ResultInfoDialog";

export default function CookieBannerInfo() {
  const { t, i18n } = useTranslation();
  const language = i18n.resolvedLanguage?.startsWith("sv") ? "SV" : "EN";

  return (
    <ResultInfoDialog label={t("banner.help.button")} title={t("banner.help.title")}>
      <p>{t("banner.help.intro")}</p>
      <ul>
        {["active", "reject", "settings", "passive"].map(item => <li key={item}>{t("banner.help." + item)}</li>)}
      </ul>
      <p>{t("banner.help.legal")}</p>
      <p>{t("banner.help.scope")}</p>
      <p className="policy-help-sources">
        <a href="https://pts.se/internet-och-telefoni/kakor-cookies"
          target="_blank" rel="noopener noreferrer">{t("banner.help.guidance")}</a>
        <a href={"https://eur-lex.europa.eu/legal-content/" + language + "/TXT/?uri=CELEX%3A32016R0679"}
          target="_blank" rel="noopener noreferrer">{t("banner.help.law")}</a>
      </p>
    </ResultInfoDialog>
  );
}
