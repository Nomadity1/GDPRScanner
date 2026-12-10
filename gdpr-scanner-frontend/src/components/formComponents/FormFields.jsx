import { Fragment, useId, useState } from "react";
import { useTranslation } from "react-i18next";
import {
  fieldDisplayName,
  fieldRelevance,
  formDisplayName,
  safeFormUrl,
} from "./formPresentation";

const pageSize = 20;

// Readable field names first; observed HTML metadata only when a row is opened.
export default function FormFields({ fields = [], entries, showForm = false }) {
  const { t } = useTranslation();
  const [selection, setSelection] = useState(null);
  const [page, setPage] = useState(0);
  const id = useId();
  const rows = entries ?? fields.map((field) => ({ field }));
  const lastPage = Math.max(0, Math.ceil(rows.length / pageSize) - 1);
  const currentPage = Math.min(page, lastPage);
  const start = currentPage * pageSize;
  const shown = rows.slice(start, start + pageSize);
  const columns = showForm ? 4 : 3;

  if (rows.length === 0)
    return <p className="form-muted">{t("forms.noFields")}</p>;

  function changePage(next) {
    setPage(next);
    setSelection(null);
  }

  return (
    <>
      <div className="consent-table-frame form-field-frame">
        <table
          className="consent-table form-fields-table"
          aria-label={t("forms.fields.identified")}
        >
          <thead>
            <tr>
              <th scope="col">{t("forms.fields.field")}</th>
              <th scope="col">{t("forms.fields.required")}</th>
              <th scope="col">{t("forms.fields.category")}</th>
              {showForm && <th scope="col">{t("forms.table.form")}</th>}
            </tr>
          </thead>
          <tbody>
            {shown.map(({ field, form, number }, offset) => {
              const index = start + offset;
              const key =
                (form?.formId ?? "fields") + ":" + (field.formFieldId ?? index);
              const open = selection === key;
              const evidenceId = id + "-field-" + index;
              const name = fieldDisplayName(field, index, t);
              const requiredKey =
                field.isRequired === true
                  ? field.requiredScope === "Group"
                    ? "group"
                    : "yes"
                  : field.isRequired === false
                    ? "notMarked"
                    : "unknown";
              const requiredTitle = {
                yes: "forms.required",
                group: "forms.requiredGroup",
                notMarked: "forms.notRequired",
                unknown: "forms.requiredUnknown",
              }[requiredKey];
              const source = safeFormUrl(form?.pageUrl);
              const metadata = [
                ["name", field.fieldName],
                ["id", field.htmlId],
                ["type", field.fieldType],
                ["autocomplete", field.autocomplete],
                ["placeholder", field.placeholder],
                [
                  "classification",
                  t("forms.category." + field.category, {
                    defaultValue: t("forms.category.Unknown"),
                  }),
                ],
                [
                  "requiredSource",
                  field.requiredSource &&
                    t("forms.requirement.source." + field.requiredSource, {
                      defaultValue: t("forms.fields.unknown"),
                    }),
                ],
                [
                  "visibility",
                  typeof field.isVisible === "boolean"
                    ? t(
                        field.isVisible
                          ? "forms.visibility.visible"
                          : "forms.visibility.hidden",
                      )
                    : null,
                ],
              ].filter(([, value]) => value != null && value !== "");
              return (
                <Fragment key={key}>
                  <tr data-selected={open || undefined}>
                    <th scope="row">
                      <button
                        type="button"
                        className="form-row-toggle"
                        aria-expanded={open}
                        aria-controls={open ? evidenceId : undefined}
                        onClick={() => setSelection(open ? null : key)}
                      >
                        <span aria-hidden="true" className="form-chevron">
                          {open ? "▾" : "▸"}
                        </span>
                        <span className="form-display-name">{name}</span>
                      </button>
                    </th>
                    <td title={t(requiredTitle)}>
                      {t("forms.fields." + requiredKey)}
                    </td>
                    <td>
                      {t("forms.fields.relevance." + fieldRelevance(field))}
                    </td>
                    {showForm && <td>{formDisplayName(form, number, t)}</td>}
                  </tr>
                  {open && (
                    <tr className="form-expanded-row">
                      <td colSpan={columns}>
                        <section
                          id={evidenceId}
                          aria-label={t("forms.fields.details", {
                            field: name,
                          })}
                        >
                          <h5>{t("forms.technical")}</h5>
                          <dl className="form-metadata">
                            {metadata.map(([label, value]) => (
                              <Fragment key={label}>
                                <dt>{t("forms.metadata." + label)}</dt>
                                <dd>{value}</dd>
                              </Fragment>
                            ))}
                          </dl>
                          {source && (
                            <a
                              href={source}
                              target="_blank"
                              rel="noopener noreferrer"
                            >
                              {t("forms.openEvidence")} ↗
                            </a>
                          )}
                        </section>
                      </td>
                    </tr>
                  )}
                </Fragment>
              );
            })}
          </tbody>
        </table>
      </div>
      {rows.length > pageSize && (
        <nav
          className="form-pagination"
          aria-label={t("forms.fields.pagination")}
        >
          <span>
            {t("forms.fields.pageRange", {
              start: start + 1,
              end: Math.min(start + pageSize, rows.length),
              total: rows.length,
            })}
          </span>
          <div>
            <button
              type="button"
              disabled={currentPage === 0}
              onClick={() => changePage(currentPage - 1)}
            >
              {t("forms.fields.previous")}
            </button>
            <button
              type="button"
              disabled={currentPage === lastPage}
              onClick={() => changePage(currentPage + 1)}
            >
              {t("forms.fields.next")}
            </button>
          </div>
        </nav>
      )}
    </>
  );
}
