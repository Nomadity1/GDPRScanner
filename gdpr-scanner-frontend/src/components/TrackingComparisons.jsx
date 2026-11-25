import ObservationComparisonTable from "./ObservationComparisonTable";

export default function TrackingComparisons({ kind, reject, accept, beforeCookies = null }) {
  if (![reject, accept].some(result => result?.status === "Completed")) return null;
  return <ObservationComparisonTable kind={kind} reject={reject} accept={accept} beforeCookies={beforeCookies} />;
}
