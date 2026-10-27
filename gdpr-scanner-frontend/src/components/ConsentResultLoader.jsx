import { useEffect, useState } from "react";
import { getConsentResult } from "../api/scanApi";
import ConsentResult from "./ConsentResult";

// ScanStatus mounts this loader after completion, when the worker has saved the result.
export default function ConsentResultLoader({ scanId }) {
  const [snapshot, setSnapshot] = useState(null);

  useEffect(() => {
    if (!scanId) return;

    const controller = new AbortController();

    const requestId = crypto.randomUUID();
    let settled = false;

    console.debug("Consent effect setup", { requestId, scanId });
    let isActive = true;

    async function load() {
      try {
        const result = await getConsentResult(scanId, controller.signal);
        if (isActive) setSnapshot({ scanId, result, error: null });
      } catch (error) {
        // Ignore requests cancelled by a new scan or by leaving the page.
        if (!isActive || controller.signal.aborted) return;
        setSnapshot({
          scanId,
          result: null,
          error:
            error instanceof Error
              ? error.message
              : "Could not load the consent result.",
        });
      } finally {
        settled = true;
        console.debug("Consent request settled", {
          requestId,
          scanId,
          aborted: controller.signal.aborted,
        });
      }
    }

    void load();
    return () => {
      isActive = false;
      console.debug("Consent effect cleanup", { requestId, scanId, settled });
      console.trace("Consent cleanup stack");
      controller.abort();
    };
  }, [scanId]);

  if (!scanId) return null;

  // Hide a previous scan's evidence immediately, before the new request finishes.
  const current = snapshot?.scanId === scanId ? snapshot : null;
  if (!current || current.error) {
    return (
      <section className="consent-card" aria-label="Cookie consent result">
        <h2>Cookie consent</h2>
        <p role={current?.error ? "alert" : "status"}>
          {current?.error || "Loading consent result..."}
        </p>
      </section>
    );
  }

  return <ConsentResult consent={current.result.consent} />;
}
