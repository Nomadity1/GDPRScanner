import { useId, useRef } from "react";
import { createPortal } from "react-dom";
import { useTranslation } from "react-i18next";

export default function MeasurementInfo({ variant = "network", inline = false }) {
  const { t } = useTranslation();
  const dialogRef = useRef(null);
  const buttonRef = useRef(null);
  const titleId = useId();
  const dialogId = useId();
  const title = t(variant === "cookieComparison" ? "comparison.cookies.about" : "measurement.about");

  return (
    <>
      <button type="button" className={`tracking-info-button${inline ? " tracking-info-inline" : ""}`} ref={buttonRef}
        aria-label={title} aria-haspopup="dialog" aria-controls={dialogId}
        onClick={event => {
          event.preventDefault();
          event.stopPropagation();
          dialogRef.current.showModal();
        }}>
        <span aria-hidden="true">ⓘ</span>
      </button>
      {createPortal(<dialog className="tracking-method-dialog" ref={dialogRef} id={dialogId} aria-labelledby={titleId}
        onClose={() => buttonRef.current?.focus()}>
        <header>
          <h3 id={titleId}>{title}</h3>
          <button type="button" onClick={() => dialogRef.current.close()}>{t("measurement.close")}</button>
        </header>
        {variant === "cookieComparison" ? <>
          <p>{t("comparison.cookies.explanation")}</p>
          {["added", "removed", "remaining", "exclusive"].map(column => <p key={column}>
            <strong>{t(`comparison.cookies.column.${column}`)}:</strong>{" "}{t(`comparison.cookies.explain.${column}`)}
          </p>)}
        </> : <>
          <p>{t("measurement.scope")}</p>
          <p><strong>0</strong> {t("measurement.zero")}{" "}<strong>–</strong> {t("measurement.missing")}</p>
          <p>{t("measurement.limits")}</p>
          <p>{t("measurement.requestCounting")}</p>
          <p>{t("measurement.result")}</p>
        </>}
      </dialog>, document.body)}
    </>
  );
}
