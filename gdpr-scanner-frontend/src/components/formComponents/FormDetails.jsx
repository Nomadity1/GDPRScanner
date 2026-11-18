import { useTranslation } from "react-i18next";

// Presents the observed attributes of one form (the first table column).
export default function FormDetails({ form, number }) {
  const { t } = useTranslation();

  return <strong>{form.name || t("forms.numbered", { number })}</strong>;
}
