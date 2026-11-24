import { useId, useRef } from "react";
import { createPortal } from "react-dom";
import { useTranslation } from "react-i18next";
import "./PrivacyPolicyInfo.css";

export default function ResultInfoDialog({ label, title, children }) {
  const { t } = useTranslation();
  const dialogRef = useRef(null);
  const buttonRef = useRef(null);
  const dialogId = useId();
  const titleId = useId();

  return (
    <div className="policy-help">
      <button type="button" className="policy-help-button" ref={buttonRef}
        aria-label={label} title={label} aria-haspopup="dialog" aria-controls={dialogId}
        onClick={() => dialogRef.current.showModal()}>
        <span aria-hidden="true">ⓘ</span>
      </button>
      {createPortal(<dialog className="policy-help-dialog" id={dialogId} ref={dialogRef} aria-labelledby={titleId}
        onClose={() => buttonRef.current?.focus()}>
        <header>
          <h3 id={titleId}>{title}</h3>
          <button type="button" onClick={() => dialogRef.current.close()}>{t("measurement.close")}</button>
        </header>
        {children}
      </dialog>, document.body)}
    </div>
  );
}
