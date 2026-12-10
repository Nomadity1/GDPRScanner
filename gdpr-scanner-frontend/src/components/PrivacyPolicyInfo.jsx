import { useTranslation } from "react-i18next";
import ResultInfoDialog from "./ResultInfoDialog";

export default function PrivacyPolicyInfo() {
  const { t, i18n } = useTranslation();
  const language = i18n.resolvedLanguage?.startsWith("sv") ? "SV" : "EN";

  return (
    <ResultInfoDialog
      label={t("policy.help.button")}
      title={t("policy.help.title")}
    >
      <p>{t("policy.help.intro")}</p>
      <p>{t("policy.help.includes")}</p>
      <ul>
        {["responsibility", "use", "sharing", "rights", "date"].map((item) => (
          <li key={item}>{t("policy.help." + item)}</li>
        ))}
      </ul>
      <p>{t("policy.help.articles")}</p>
      <p className="policy-help-sources">
        <a
          href={
            "https://eur-lex.europa.eu/legal-content/" +
            language +
            "/TXT/?uri=CELEX%3A32016R0679"
          }
          target="_blank"
          rel="noopener noreferrer"
        >
          {t("policy.help.law")}
        </a>
        <a
          href="https://www.imy.se/vanliga-fragor-och-svar/vad-ska-en-integritetspolicy-innehalla/"
          target="_blank"
          rel="noopener noreferrer"
        >
          {t("policy.help.guidance")}
        </a>
      </p>
    </ResultInfoDialog>
  );
}
