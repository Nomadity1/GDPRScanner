import { useTranslation } from "react-i18next";

// Lists the fields identified in one form, named by their classified category.
export default function FormFields({ fields = [] }) {
  const { t } = useTranslation();

  if (fields.length === 0) return <p className="form-muted">{t("forms.noFields")}</p>;

  return (
    <ul className="form-fields">
      {fields.map((field) => {
        const name = field.label || field.fieldName || field.htmlId;
        return (
          <li key={field.formFieldId}>
            <strong className="form-field-category">
              {t(`forms.category.${field.category}`, { defaultValue: t("forms.category.Unknown") })}
            </strong>
            {name && <span className="form-muted"> ({t("forms.field", { field: name })})</span>}
            {field.isRequired && <span className="form-muted"> – {t("forms.required")}</span>}
          </li>
        );
      })}
    </ul>
  );
}
