import { useTranslation } from "react-i18next";

// Presents the observation label or number in the first table column.
export default function FormDetails({ form, number }) {
  const { t } = useTranslation();

  return (
    <strong>
      {form.isStandalone ? t("forms.standaloneFields") : number}
    </strong>
  );
}
