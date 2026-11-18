import { useId } from "react";
import { useTranslation } from "react-i18next";

export default function FormObservations({ observations = [] }) {
  const { t } = useTranslation();
  const headingId = useId();

  return (
    <section aria-labelledby={headingId}>
      <h2 id={headingId}>{t("forms.title")}</h2>

      {observations.length === 0 ? (
        <p>{t("forms.empty")}</p>
      ) : (
        <ul>
          {observations.map((form, index) => (
            <li key={form.formId ?? form.id}>
              <strong>{form.name || t("forms.numbered", { number: index + 1 })}</strong>
              {form.action && <> {"—"} {t("forms.destination", { destination: form.action })}</>}
              {form.method && <> {"—"} {t("forms.method", { method: form.method })}</>}
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
