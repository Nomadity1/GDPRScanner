import { useId, useLayoutEffect, useRef, useState } from "react";
import { createPortal } from "react-dom";
import "./ExternalConnections.css";

// Shared disclosure cards for result summaries. The caller owns the open panel.
export default function ResultSummaryCards({
  items, selected, onSelect, panelId, headingId, label, className = "",
}) {
  const helpId = useId();
  const [activeHelp, setActiveHelp] = useState(null);
  const anchorRef = useRef(null);
  const tooltipRef = useRef(null);
  const closeTimer = useRef(null);
  const modeRef = useRef(null);
  const pointerTypeRef = useRef(null);
  const description = items.find(item => item.key === activeHelp)?.description;

  function clearCloseTimer() {
    clearTimeout(closeTimer.current);
  }

  function showHelp(item, anchor, mode) {
    if (!item.description) return;
    clearCloseTimer();
    anchorRef.current = anchor;
    modeRef.current = mode;
    setActiveHelp(item.key);
  }

  function hideHelp(key) {
    clearCloseTimer();
    setActiveHelp(current => current === key ? null : current);
  }

  function leaveHelp(key) {
    if (modeRef.current === "focus" || activeHelp !== key) return;
    clearCloseTimer();
    // Allow crossing the gap between the card and its hoverable tooltip.
    closeTimer.current = setTimeout(() => hideHelp(key), 160);
  }

  useLayoutEffect(() => {
    if (!activeHelp || !description) return;
    const anchor = anchorRef.current;
    const tooltip = tooltipRef.current;
    if (!anchor || !tooltip) return;

    function positionTooltip() {
      const rect = anchor.getBoundingClientRect();
      const bounds = tooltip.getBoundingClientRect();
      const margin = 12;
      const gap = 8;
      const viewportWidth = document.documentElement.clientWidth;
      const viewportHeight = window.innerHeight;
      const left = Math.max(margin, Math.min(
        rect.left + (rect.width - bounds.width) / 2,
        viewportWidth - bounds.width - margin,
      ));
      const top = rect.top >= bounds.height + gap + margin
        ? rect.top - bounds.height - gap : rect.bottom + gap;
      tooltip.style.left = left + "px";
      tooltip.style.top = Math.max(margin, Math.min(
        top, viewportHeight - bounds.height - margin,
      )) + "px";
      tooltip.style.visibility = rect.bottom < 0 || rect.top > viewportHeight ? "hidden" : "visible";
    }

    function dismissOutside(event) {
      if (!anchor.contains(event.target) && !tooltip.contains(event.target)) {
        clearTimeout(closeTimer.current);
        setActiveHelp(null);
      }
    }

    function dismissOnEscape(event) {
      if (event.key === "Escape") {
        clearTimeout(closeTimer.current);
        setActiveHelp(null);
      }
    }

    positionTooltip();
    window.addEventListener("resize", positionTooltip);
    window.addEventListener("scroll", positionTooltip, true);
    document.addEventListener("pointerdown", dismissOutside);
    document.addEventListener("keydown", dismissOnEscape);
    return () => {
      clearTimeout(closeTimer.current);
      window.removeEventListener("resize", positionTooltip);
      window.removeEventListener("scroll", positionTooltip, true);
      document.removeEventListener("pointerdown", dismissOutside);
      document.removeEventListener("keydown", dismissOnEscape);
    };
  }, [activeHelp, description, selected]);

  return (
    <>
      <div className={"external-counts " + className} role="group" aria-label={label}>
        {items.map(item => {
          const { key, label: title, count, accessibleLabel, description: help } = item;
          const descriptionId = help ? helpId + "-" + key : undefined;
          return (
            <button type="button" className="external-count-button" key={key}
              aria-pressed={selected === key} aria-expanded={selected === key}
              aria-controls={selected === key ? panelId : undefined}
              aria-label={accessibleLabel} aria-describedby={descriptionId}
              onPointerEnter={event => {
                if (event.pointerType !== "touch") showHelp(item, event.currentTarget, "hover");
              }}
              onPointerLeave={event => {
                if (event.pointerType !== "touch") leaveHelp(key);
              }}
              onFocus={event => showHelp(item, event.currentTarget, "focus")}
              onBlur={() => hideHelp(key)}
              onPointerDown={event => {
                pointerTypeRef.current = event.pointerType;
                if (event.pointerType === "touch") showHelp(item, event.currentTarget, "touch");
              }}
              onClick={() => {
                // Touch opens the usual result view and keeps its explanation available.
                if (pointerTypeRef.current !== "touch") hideHelp(key);
                pointerTypeRef.current = null;
                onSelect(selected === key ? null : key);
              }}>
              <span id={selected === key ? headingId : undefined} className="external-count-label">{title}</span>
              <strong className="external-count-number">{count}</strong>
              {help && activeHelp !== key && (
                <span id={descriptionId} className="summary-card-help-text">{help}</span>
              )}
            </button>
          );
        })}
      </div>
      {description && createPortal(
        <div ref={tooltipRef} id={helpId + "-" + activeHelp} className="summary-card-tooltip" role="tooltip"
          onPointerEnter={clearCloseTimer} onPointerLeave={event => {
            if (event.pointerType !== "touch") leaveHelp(activeHelp);
          }}>
          {description}
        </div>,
        document.body,
      )}
    </>
  );
}
