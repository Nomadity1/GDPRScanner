import { useEffect, useState } from "react";
import { getAcceptResult } from "../api/scanApi";
import AcceptResult from "./AcceptResult";

export default function AcceptResultLoader({ scanId }) {
  const [snapshot, setSnapshot] = useState(null);

  useEffect(() => {
    if (!scanId) return undefined;

    const controller = new AbortController();
    let active = true;

    async function load() {
      try {
        const result = await getAcceptResult(scanId, controller.signal);

        if (active) {
          setSnapshot({ scanId, result, error: null });
        }
      } catch (error) {
        if (!active || controller.signal.aborted) return;

        setSnapshot({
          scanId,
          result: null,
          error:
            error instanceof Error
              ? error.message
              : "Could not load the Accept result.",
        });
      }
    }

    void load();

    return () => {
      active = false;
      controller.abort();
    };
  }, [scanId]);

  if (!scanId) return null;

  const current = snapshot?.scanId === scanId ? snapshot : null;

  if (!current || current.error) {
    return (
      <section className="accept-card" aria-label="Accept result">
        <h2>After Accept</h2>
        <p role={current?.error ? "alert" : "status"}>
          {current?.error || "Loading Accept result..."}
        </p>
      </section>
    );
  }

  // The endpoint can return HTTP 200 while the Accept result is null.
  if (!current.result.accept) {
    return (
      <section className="accept-card" aria-label="Accept result">
        <h2>After Accept</h2>
        <p role="status">
          The Accept scenario result is not available for this scan.
        </p>
      </section>
    );
  }

  return <AcceptResult accept={current.result.accept} />;
}
