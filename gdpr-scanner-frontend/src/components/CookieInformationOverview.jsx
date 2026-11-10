import { useEffect, useState } from "react";
import { getCookieInformation } from "../api/scanApi";

const statuses = {
  Found: ["Found", "A link to cookie information or settings was found on the scanned page."],
  NotDetected: ["Not detected", "No link to cookie information was detected on the scanned page."],
  CouldNotCheck: ["Could not check", "The scanner could not check this page for cookie information."],
};

function getWebUrl(value) {
  try {
    const url = new URL(value);
    return url.protocol === "https:" || url.protocol === "http:" ? url.href : null;
  } catch {
    return null;
  }
}

export default function CookieInformationOverview({ scanId, compact = false }) {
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
  const [label, description] = Object.hasOwn(statuses, status)
    ? statuses[status]
    : ["Unavailable", "No cookie information result is available for this scan."];
  const informationUrl = status === "Found" ? getWebUrl(observation.informationUrl) : null;

  if (compact) {
    if (!current) return <p role="status" className="tracking-policy">Loading cookie information…</p>;

    return (
      <p className="tracking-policy">
        {current.error ? "Could not load the cookie information result." : description}
        {informationUrl && (
          <>{" "}<a href={informationUrl} target="_blank" rel="noopener noreferrer">Open cookie information</a></>
        )}
      </p>
    );
  }

  return (
    <section className="result-group" aria-label="Cookie information">
      <header className="result-group-heading"><h2>Cookie information</h2></header>
      {!current ? (
        <p role="status">Loading cookie information…</p>
      ) : current.error ? (
        <p role="alert">Could not load the cookie information result.</p>
      ) : (
        <>
          <span className="policy-badge" data-state={status}>{label}</span>
          <p>{description}</p>
          {informationUrl && (
            <div className="policy-link-box">
              <a href={informationUrl} target="_blank" rel="noopener noreferrer">
                {observation.matchedLinkText || "Open cookie information"}
              </a>
              <span className="policy-link-address">{informationUrl}</span>
            </div>
          )}
        </>
      )}
    </section>
  );
}
