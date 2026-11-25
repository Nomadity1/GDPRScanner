import { useTranslation } from "react-i18next";

// Lists the fields identified in one form, named by their classified category.
export default function FormFields({ fields = [] }) {
  const { t } = useTranslation();

  if (fields.length === 0)
    return <p className="form-muted">{t("forms.noFields")}</p>;

  return (
    <ul className="form-fields">
      {fields.map((field) => {
        const name =
          field.label || field.fieldName || field.fieldType || field.htmlId;
        return (
          <li key={field.formFieldId}>
            <strong className="form-field-category">
              {t(`forms.category.${field.category}`, {
                defaultValue: t("forms.category.Unknown"),
              })}
            </strong>
            <ul>
              {name && (
                <li>
                  <span className="form-muted">
                    {" "}
                    {t("forms.field", { field: name })}
                  </span>
                </li>
              )}
              {field.fieldType && (
                <li>
                  <span className="form-muted">
                    {" "}
                    {t("forms.fieldType", { type: field.fieldType })}
                  </span>
                </li>
              )}
              <li>
                {field.isRequired && (
                  <span className="form-muted">{t("forms.required")}</span>
                )}
                {!field.isRequired && (
                  <span className="form-muted">{t("forms.notRequired")}</span>
                )}
              </li>
            </ul>
          </li>
        );
      })}
    </ul>
  );
}
