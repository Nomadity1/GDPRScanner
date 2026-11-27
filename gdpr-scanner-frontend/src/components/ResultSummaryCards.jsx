import "./ExternalConnections.css";

// Shared disclosure cards for result summaries. The caller owns the open panel.
export default function ResultSummaryCards({
  items, selected, onSelect, panelId, headingId, label, className = "",
}) {
  return (
    <div className={"external-counts " + className} role="group" aria-label={label}>
      {items.map(({ key, label: title, count, accessibleLabel }) => (
        <button type="button" className="external-count-button" key={key}
          aria-pressed={selected === key} aria-expanded={selected === key}
          aria-controls={selected === key ? panelId : undefined}
          aria-label={accessibleLabel}
          onClick={() => onSelect(selected === key ? null : key)}>
          <span id={selected === key ? headingId : undefined} className="external-count-label">{title}</span>
          <strong className="external-count-number">{count}</strong>
        </button>
      ))}
    </div>
  );
}
