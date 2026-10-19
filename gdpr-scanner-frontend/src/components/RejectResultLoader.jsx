import { useEffect, useState } from "react";
import { getRejectResult } from "../api/scanApi";
import RejectResult from "./RejectResult";

/** Loads saved Reject results after scan completion and prevents obsolete scan responses from being displayed. */
export default function RejectResultLoader({ scanId }) {
  const [snapshot, setSnapshot] = useState(null);

  useEffect(() => {
    if (!scanId) return;
    const controller = new AbortController();
    let isActive = true;

    async function load() {
      try {
        const result = await getRejectResult(scanId, controller.signal);
        if (isActive) setSnapshot({ scanId, result, error: null });
      } catch (error) {
        if (!isActive || controller.signal.aborted) return;
        setSnapshot({ scanId, result: null, error: error instanceof Error ? error.message : "Could not load the Reject result." });
      }
    }
    void load();
    return () => {
      isActive = false;
      controller.abort();
    };
  }, [scanId]);

  if (!scanId) return null;
  const current = snapshot?.scanId === scanId ? snapshot : null;
  if (!current || current.error) {
    return (
      <section className="reject-card" aria-label="Reject result">
        <h2>After Reject</h2>
        <p role={current?.error ? "alert" : "status"}>{current?.error || "Loading Reject result..."}</p>
      </section>
    );
  }
  return <RejectResult reject={current.result.reject} />;
}
