import { useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import ConsentStateBadge from "./ConsentStateBadge";

function requestAddress(url) {
  if (!url) return null;
  try {
    return new URL(url);
  } catch {
    return null;
  }
}

export default function NetworkRequestDetails({ request, showDomain = false, showConsent = false, showParty = true, children }) {
  const { t, i18n } = useTranslation();
  const pathField = useRef(null);
  const urlDetails = useRef(null);
  const urlField = useRef(null);
  const [copyStatus, setCopyStatus] = useState(null);
  const type = request.resourceType || "other";
  const address = requestAddress(request.requestUrl);
  const path = address?.pathname;
  const domain = request.domain || address?.hostname;
  const shortened = path?.length > 32;
  const previewPath = shortened ? `${path.slice(0, 13)}…${path.slice(-10)}` : path;
  const summary = showDomain && domain ? `${domain}${previewPath ?? ""}` : previewPath;
  const resource = t(`network.resource.${type}`, { defaultValue: type });
  const party = t(`cookie.party.${request.partyType}`, { defaultValue: t("cookie.party.unknown") });

  async function copyAddress(value, field, details) {
    try {
      await navigator.clipboard.writeText(value);
      setCopyStatus(details ? "copied" : "pathCopied");
    } catch {
      if (!field.current) return;
      if (details?.current) details.current.open = true;
      field.current.focus();
      field.current.select();
      setCopyStatus(details ? "copyUnavailable" : "pathCopyUnavailable");
    }
  }

  return (
    <details className="network-request" lang={i18n.resolvedLanguage}>
      <summary>
        {summary ? <code>{summary}</code> : resource}
        {(request.occurrenceCount ?? 1) > 1 && <> · {t("network.occurrences", { count: request.occurrenceCount })}</>}
      </summary>
      <div className="network-request-metadata">
        {resource}{showParty && <> · {party}</>}
      </div>
      {showConsent && <p><ConsentStateBadge consentState={request.consentState} /></p>}
      {children}
      {shortened && (
        <div className="network-url-actions">
          <label>
            {t("network.fullPath")}
            <input ref={pathField} className="network-url-field" value={path} readOnly spellCheck={false} />
          </label>
          <button
            type="button"
            className="network-copy-url"
            aria-label={t("network.copyPathLabel")}
            onClick={() => copyAddress(path, pathField)}
          >
            {t("network.copyUrl")}
          </button>
        </div>
      )}
      {request.requestUrl && (
        <div className="network-url-actions">
          <details className="network-full-url" ref={urlDetails}>
            <summary>{t("network.fullUrl")}</summary>
            <input
              ref={urlField}
              type="text"
              className="network-url-field"
              aria-label={t("network.fullUrl")}
              value={request.requestUrl}
              readOnly
              spellCheck={false}
              onFocus={event => event.currentTarget.select()}
            />
          </details>
          <button
            type="button"
            className="network-copy-url"
            aria-label={t("network.copyUrlLabel")}
            onClick={() => copyAddress(request.requestUrl, urlField, urlDetails)}
          >
            {t("network.copyUrl")}
          </button>
          <span className="network-copy-status" role="status">
            {copyStatus && t(`network.${copyStatus}`)}
          </span>
        </div>
      )}
    </details>
  );
}
