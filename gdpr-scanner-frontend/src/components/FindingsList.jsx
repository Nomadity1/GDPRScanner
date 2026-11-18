import { useTranslation } from "react-i18next";

// Displays findings grouped by type, with supporting evidence when available.
// Receives API data through props; does not fetch data or evaluate rules.
// An empty list does not confirm that the website is legally compliant.

const findingGroups = ["Observed", "PotentialIssue", "ManualReviewRequired"];

function findingDescription(finding, t, language) {
  const key = `policy.finding.${finding.ruleId}.description`;
  if (finding.ruleId === "FORM-004" && finding.formFieldCategories?.length > 0 && finding.evidence?.length > 0) {
    const categories = finding.formFieldCategories.map(category =>
      t(`forms.category.${category}`, { defaultValue: t("forms.category.Unknown") }),
    );
    return t("policy.finding.FORM-004.withCategories", {
      count: finding.evidence.length,
      categories: new Intl.ListFormat(language).format(categories),
    });
  }

  return t(key, { defaultValue: finding.description });
}

// Only allow HTTP and HTTPS source links.
function isSafeSourceUrl(value) {
  try {
    const url = new URL(value);
    return url.protocol === "https:" || url.protocol === "http:";
  } catch {
    return false;
  }
}

export default function FindingsList({ findings = [] }) {
  const { t, i18n } = useTranslation();
  const items = findings ?? [];

  if (items.length === 0) {
    return (
      <section className="findings-panel" aria-label={t("policy.findings.label")}>
        <h2>{t("policy.findings.title")}</h2>
        <p>{t("policy.findings.empty")}</p>
      </section>
    );
  }

  // Keep unexpected finding types visible instead of silently hiding them.
  const unknownItems = items.filter(
    (finding) => !findingGroups.includes(finding.type),
  );

  const groups = findingGroups.map((type) => ({
    type,
    title: t(`policy.findings.group.${type}`),
    items: items.filter((finding) => finding.type === type),
  }));

  if (unknownItems.length > 0) {
    groups.push({
      type: "Other",
      title: t("policy.findings.group.Other"),
      items: unknownItems,
    });
  }

  return (
    <section className="findings-panel" aria-label={t("policy.findings.label")}>
      <h2>{t("policy.findings.title")}</h2>

      {groups
        .filter((group) => group.items.length > 0)
        .map((group) => (
          <section className="finding-group" data-type={group.type} key={group.type} aria-label={group.title}>
            <h3>{group.title}</h3>

            {group.items.map((finding) => (
              <article className="finding-card" key={finding.id}>
                <h4>{t(`policy.finding.${finding.ruleId}.title`, { defaultValue: finding.title })}</h4>
                <p>{findingDescription(finding, t, i18n.resolvedLanguage)}</p>

                {/* Evidence may contain text, a source URL, or both. */}
                {finding.evidence?.length > 0 && (
                  <div className="finding-evidence">
                    <h5>{t("policy.findings.evidence")}</h5>
                    <ul>
                      {finding.evidence.map((evidence) => (
                        <li key={evidence.observationId}>
                          {evidence.text && <p>{evidence.text}</p>}

                          {isSafeSourceUrl(evidence.sourceUrl) && (
                            <a
                              href={evidence.sourceUrl}
                              target="_blank"
                              rel="noopener noreferrer"
                            >
                              {evidence.sourceUrl}
                            </a>
                          )}

                          {!evidence.text &&
                            !isSafeSourceUrl(evidence.sourceUrl) && (
                              <p>{t("policy.findings.evidenceUnavailable")}</p>
                            )}
                        </li>
                      ))}
                    </ul>
                  </div>
                )}
              </article>
            ))}
          </section>
        ))}
    </section>
  );
}
