import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import { getCookieInformation } from "../api/scanApi";

const statuses = new Set(["Found", "NotDetected", "CouldNotCheck"]);

function getWebUrl(value) {
  try {
    const url = new URL(value);
    return url.protocol === "https:" || url.protocol === "http:" ? url.href : null;
  } catch {
    return null;
  }
}

export default function CookieInformationOverview({ scanId, compact = false }) {
  const { t } = useTranslation();
  const [snapshot, setSnapshot] = useState(null);

  useEffect(() => {
    if (!scanId) return;
    const controller = new AbortController();
    async function load() {
      try {
        const result = await getCookieInformation(scanId, controller.signal);
        if (!controller.signal.aborted) setSnapshot({ scanId, observation: result.cookieInformation });
      } catch {
        if (!controller.signal.aborted) setSnapshot({ scanId, error: true });
      }
    }
    void load();
    return () => controller.abort();
  }, [scanId]);

  if (!scanId) return null;

  const current = snapshot?.scanId === scanId ? snapshot : null;
  const observation = current?.observation;
  const status = observation?.detectionStatus;
  const statusKey = statuses.has(status) ? status : "unavailable";
  const label = t(`cookieInfo.${statusKey}.label`);
  const description = t(`cookieInfo.${statusKey}.description`);
  const informationUrl = status === "Found" ? getWebUrl(observation.informationUrl) : null;

  if (compact) {
    if (!current) return <p role="status" className="tracking-policy">{t("cookieInfo.loading")}</p>;

    return (
      <p className="tracking-policy">
        {informationUrl
          ? <a href={informationUrl} target="_blank" rel="noopener noreferrer">{t("cookieInfo.open")}</a>
          : current.error ? t("cookieInfo.error") : description}
      </p>
    );
  }

  return (
    <section className="result-group" aria-label={t("cookieInfo.title")}>
      <header className="result-group-heading"><h2>{t("cookieInfo.title")}</h2></header>
      {!current ? (
        <p role="status">{t("cookieInfo.loading")}</p>
      ) : current.error ? (
        <p role="alert">{t("cookieInfo.error")}</p>
      ) : (
        <>
          <span className="policy-badge" data-state={status}>{label}</span>
          <p>{description}</p>
          {informationUrl && (
            <div className="policy-link-box">
              <a href={informationUrl} target="_blank" rel="noopener noreferrer">
                {observation.matchedLinkText || t("cookieInfo.open")}
              </a>
              <span className="policy-link-address">{informationUrl}</span>
            </div>
          )}
        </>
      )}
    </section>
  );
}
