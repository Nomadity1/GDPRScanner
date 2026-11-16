import CookieDetails from "./CookieDetails";
import NetworkObservations from "./NetworkObservations";

export default function ScenarioTrackingObservations({ cookies, requests, scenario }) {
  return (
    <>
      {cookies?.length > 0 && (
        <details className="network-request-details">
          <summary>View cookies after {scenario} ({cookies.length})</summary>
          <ul>
            {cookies.map(cookie => <li key={cookie.id}><CookieDetails cookie={cookie} /></li>)}
          </ul>
        </details>
      )}
      {requests?.length > 0 && (
        <NetworkObservations observations={requests} scenario={scenario === "Accept" ? "Accepted" : "Rejected"} />
      )}
    </>
  );
}
