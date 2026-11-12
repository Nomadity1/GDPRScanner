import i18n from "i18next";
import { initReactI18next } from "react-i18next";
import en from "./en.json";
import sv from "./sv.json";

const storageKey = "gdpr-scanner-language";
let language = "en";
try {
  if (localStorage.getItem(storageKey) === "sv") language = "sv";
} catch {
  // Keep the default when storage is unavailable.
}

void i18n.use(initReactI18next).init({
  resources: { en: { translation: en }, sv: { translation: sv } },
  lng: language,
  supportedLngs: ["en", "sv"],
  fallbackLng: "en",
  keySeparator: false,
  initAsync: false,
  interpolation: { escapeValue: false },
});

document.documentElement.lang = language;

export function changeReportLanguage(value) {
  void i18n.changeLanguage(value);
  document.documentElement.lang = value;
  try {
    localStorage.setItem(storageKey, value);
  } catch {
    // The selected language still applies to this page.
  }
}

export default i18n;
