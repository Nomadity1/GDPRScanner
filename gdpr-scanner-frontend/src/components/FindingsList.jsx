// Displays findings grouped by type, with supporting evidence when available.
// Receives API data through props; does not fetch data or evaluate rules.
// An empty list does not confirm that the website is legally compliant.

const findingGroups = [
  { type: "Observed", title: "Observed" },
  { type: "PotentialIssue", title: "Potential issues" },
  { type: "ManualReviewRequired", title: "Manual review required" },
];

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
  const items = findings ?? [];

  if (items.length === 0) {
    return (
      <section className="findings-panel" aria-label="Scan findings">
        <h2>Findings</h2>
        <p>
          No findings are available for this scan. This does not confirm GDPR
          compliance.
        </p>
      </section>
    );
  }

  // Keep unexpected finding types visible instead of silently hiding them.
  const unknownItems = items.filter(
    (finding) => !findingGroups.some((group) => group.type === finding.type),
  );

  const groups = findingGroups.map((group) => ({
    ...group,
    items: items.filter((finding) => finding.type === group.type),
  }));

  if (unknownItems.length > 0) {
    groups.push({
      type: "Other",
      title: "Other findings",
      items: unknownItems,
    });
  }

  return (
    <section className="findings-panel" aria-label="Scan findings">
      <h2>Findings</h2>

      {groups
        .filter((group) => group.items.length > 0)
        .map((group) => (
          <section className="finding-group" data-type={group.type} key={group.type} aria-label={group.title}>
            <h3>{group.title}</h3>

            {group.items.map((finding) => (
              <article className="finding-card" key={finding.id}>
                <h4>{finding.title}</h4>
                <p>{finding.description}</p>

                {/* Evidence may contain text, a source URL, or both. */}
                {finding.evidence?.length > 0 && (
                  <div className="finding-evidence">
                    <h5>Supporting evidence</h5>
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
                              <p>Supporting details are not available.</p>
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
