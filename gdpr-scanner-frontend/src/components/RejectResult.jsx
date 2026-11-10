import ConsentStateBadge from "./ConsentStateBadge";
import ScenarioTrackingObservations from "./ScenarioTrackingObservations";
import { countNetworkRequests } from "./countNetworkRequests";
import "./RejectResult.css";

/** Displays the Reject attempt separately from the overall scan status.
 * Only completed measurements show differences; request differences describe observation windows.
 */
export default function RejectResult({ reject, showCookies = true }) {
  const labels = {
    NotAttempted: "Not attempted",
    ControlMissing: "Direct Reject unavailable",
    SettingsUnsupported: "Settings flow unsupported",
    InteractionFailed: "Interaction failed",
    ObservationFailed: "Observation failed",
    Completed: "Measurement completed",
  };
  const messages = {
    NotAttempted: "The Reject scenario was not attempted.",
    SettingsUnsupported: "No direct Reject control was found, and the cookie settings flow is not supported.",
    ControlMissing: "No usable direct Reject control was identified. Rejecting through cookie settings may require additional steps.",
    InteractionFailed: "The Reject control could not be interacted with.",
    ObservationFailed: "The observations after Reject could not be collected.",
  };
  const completed = reject?.status === "Completed";
  const failed = ["InteractionFailed", "ObservationFailed"].includes(reject?.status);

  return (
    <section className="reject-card" aria-label="Reject result">
      <div className="reject-heading">
        <h2>After Reject</h2>
        {reject && <span className="reject-badge" data-status={reject.status}>{labels[reject.status] ?? "Unknown status"}</span>}
      </div>

      {!reject && <p>Reject result is not available for this scan.</p>}
      {reject && !completed && (
        <p role={failed ? "alert" : undefined}>
          {(reject.status === "ControlMissing" ? messages.ControlMissing : reject.errorMessage?.trim()) || messages[reject.status] || "The Reject result has an unrecognized status."}
        </p>
      )}
      {reject?.status === "SettingsUnsupported" && <p className="reject-note">Supported settings flows currently cover Cookiebot dialogs with identifiable optional categories.</p>}
      {reject?.rejectionMethod && reject.rejectionMethod !== "None" && (
        <p>Rejection method: {{ DirectControl: "Direct Reject control", SettingsFlow: "Cookie settings" }[reject.rejectionMethod] ?? "Unknown method"}</p>
      )}
      {completed && (
        <>
          <p>{reject.rejectionMethod === "SettingsFlow"
            ? "Optional categories were verified as disabled, the selection was saved and the observation window completed."
            : "Reject was clicked and the observation window completed."}</p>
          <dl className="reject-totals">
            <div><dt>Cookies after Reject</dt><dd>{reject.cookies?.length ?? 0}</dd></div>
            <div><dt>Requests during Reject</dt><dd>{countNetworkRequests(reject.networkRequests ?? [])}</dd></div>
          </dl>
          <ScenarioTrackingObservations
            cookies={showCookies ? reject.cookies : undefined}
            requests={reject.networkRequests}
            scenario="Reject"
          />
          {reject.comparison ? <RejectDifferences comparison={reject.comparison} /> : (
            <p>The comparison with Before consent is not available.</p>
          )}
        </>
      )}
      {reject && !completed && <p className="reject-note">No completed Reject comparison is available.</p>}
    </section>
  );
}

function RejectDifferences({ comparison }) {
  const groups = [
    { key: "addedCookies", title: "Cookies added after Reject", type: "cookie" },
    { key: "removedCookies", title: "Cookies no longer present after Reject", type: "cookie" },
    { key: "remainingCookies", title: "Cookies present before and after Reject", type: "cookie" },
    { key: "addedRequests", title: "Requests observed only during Reject", type: "request" },
    { key: "removedRequests", title: "Requests observed only before Reject", type: "request" },
    { key: "remainingRequests", title: "Requests observed in both windows", type: "request" },
  ];

  return (
    <section aria-label="Reject comparison" className="reject-comparison">
      <h3>Compared with Before consent</h3>
      <p className="reject-note">
        Requests are compared by URL and resource type, with repeated identities shown once.
        A request not observed during Reject is not proof that it was blocked.
      </p>
      {groups.map(({ key, title, type }) => {
        const observations = comparison[key] ?? [];
        return (
          <details className="reject-difference" key={key}>
            <summary>{title} ({observations.length})</summary>
            {observations.length === 0 ? <p>No observations in this group.</p> : (
              <ul>
                {observations.map((item) => (
                  <li key={item.id}>
                    {type === "cookie" ? (
                      <><strong>{item.name}</strong> — {item.domain} · {item.path}</>
                    ) : (
                      <><span>{item.requestUrl}</span> — {item.resourceType}</>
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
