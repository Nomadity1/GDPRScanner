import ConsentStateBadge from "./ConsentStateBadge";
import ScenarioTrackingObservations from "./ScenarioTrackingObservations";
import { countNetworkRequests } from "./countNetworkRequests";
import "./AcceptResult.css";

const statusLabels = {
  NotAttempted: "Not attempted",
  ControlMissing: "Accept control unavailable",
  InteractionFailed: "Interaction failed",
  ObservationFailed: "Observation failed",
  SettingsUnsupported: "Settings flow unsupported",
  Completed: "Measurement completed",
};

const statusMessages = {
  NotAttempted: "The Accept scenario was not attempted.",
  ControlMissing: "No usable Accept control was identified.",
  InteractionFailed: "The Accept control could not be interacted with.",
  ObservationFailed: "The observations after Accept could not be collected.",
  SettingsUnsupported: "The Accept settings flow is not supported.",
};

const methodLabels = {
  None: "Not specified",
  DirectControl: "Direct Accept control",
  SettingsFlow: "Cookie settings",
};

export default function AcceptResult({ accept, showCookies = true }) {
  const status = accept?.status;
  const completed = status === "Completed";
  const failed = ["InteractionFailed", "ObservationFailed"].includes(status);

  return (
    <section className="accept-card" aria-label="Accept result">
      <div className="accept-heading">
        <h2>After Accept</h2>

        {accept && (
          <span className="accept-badge" data-status={status}>
            {statusLabels[status] ?? "Unknown status"}
          </span>
        )}
      </div>

      {!accept && <p>Accept result is not available for this scan.</p>}

      {accept && !completed && (
        <p role={failed ? "alert" : undefined}>
          {accept.errorMessage?.trim() ||
            statusMessages[status] ||
            "The Accept result has an unrecognized status."}
        </p>
      )}

      {accept?.acceptanceMethod && accept.acceptanceMethod !== "None" && (
        <p>
          Acceptance method:{" "}
          {methodLabels[accept.acceptanceMethod] ?? "Unknown method"}
        </p>
      )}

      {completed && (
        <>
          <p>
            The Accept interaction and observation window completed. This does
            not by itself prove that the website respected consent.
          </p>

          <dl className="accept-totals">
            <div>
              <dt>Cookies after Accept</dt>
              <dd>{accept.cookies?.length ?? 0}</dd>
            </div>
            <div>
              <dt>Requests during Accept</dt>
              <dd>{countNetworkRequests(accept.networkRequests ?? [])}</dd>
            </div>
          </dl>

          <ScenarioTrackingObservations
            cookies={showCookies ? accept.cookies : undefined}
            requests={accept.networkRequests}
            scenario="Accept"
          />
          {accept.comparison ? (
            <AcceptDifferences comparison={accept.comparison} />
          ) : (
            <p>The comparison with Before consent is not available.</p>
          )}
        </>
      )}

      {accept && !completed && (
        <p className="accept-note">
          No completed Accept comparison is available.
        </p>
      )}
    </section>
  );
}

function AcceptDifferences({ comparison }) {
  const groups = [
    {
      key: "addedCookies",
      title: "Cookies added after Accept",
      type: "cookie",
    },
    {
      key: "removedCookies",
      title: "Cookies no longer present after Accept",
      type: "cookie",
    },
    {
      key: "remainingCookies",
      title: "Cookies present before and after Accept",
      type: "cookie",
    },
    {
      key: "addedRequests",
      title: "Requests observed only during Accept",
      type: "request",
    },
    {
      key: "removedRequests",
      title: "Requests observed only before Accept",
      type: "request",
    },
    {
      key: "remainingRequests",
      title: "Requests observed in both windows",
      type: "request",
    },
  ];

  return (
    <section className="accept-comparison" aria-label="Accept comparison">
      <h3>Compared with Before consent</h3>

      <p className="accept-note">
        Network request differences describe the measured observation windows.
        They do not by themselves prove that a request was blocked.
      </p>

      {groups.map(({ key, title, type }) => {
        const items = comparison[key] ?? [];

        return (
          <details className="accept-difference" key={key}>
            <summary>
              {title} ({items.length})
            </summary>

            {items.length === 0 ? (
              <p>No observations in this group.</p>
            ) : (
              <ul>
                {items.map((item, index) => (
                  <li
                    key={
                      item.id ??
                      `${item.name ?? item.requestUrl}-${item.domain ?? item.resourceType}-${index}`
                    }
                  >
                    {type === "cookie" ? (
                      <>
                        <strong>{item.name}</strong>
                        {" — "}
                        {item.domain} · {item.path}
                      </>
                    ) : (
                      <>
                        <span>{item.requestUrl}</span>
                        {" — "}
                        {item.resourceType}
                      </>
                    )}

                    {" "}<ConsentStateBadge consentState={item.consentState} />
                  </li>
                ))}
              </ul>
            )}
          </details>
        );
      })}
    </section>
  );
}
