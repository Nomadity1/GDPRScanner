import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import {
  getCookieObservations,
  getNetworkObservations,
  getFormObservations,
} from "../api/scanApi";
import CookieObservations from "./CookieObservations";
import NetworkObservations from "./NetworkObservations";
import FormObservations from "./FormObservations";
import "./ObservationResultsLoader.css";

const resultTypes = {
  cookies: {
    title: "Cookies",
    load: getCookieObservations,
    View: CookieObservations,
  },
  network: {
    title: "Network requests",
    load: getNetworkObservations,
    View: NetworkObservations,
  },
  forms: { title: "Forms", load: getFormObservations, View: FormObservations },
};

// Fetch results only when ScanStatus mounts this component after completion.
// The existing display components still receive observation arrays, not scan IDs.
export default function ObservationResultsLoader({ scanId, kind }) {
  const { t } = useTranslation();
  const [snapshot, setSnapshot] = useState(null);
  const { title, load, View } = resultTypes[kind];

  useEffect(() => {
    if (!scanId) return;
    const controller = new AbortController();
    let isActive = true;

    async function loadResult() {
      try {
        const result = await load(scanId, controller.signal);
        // Do not turn missing or malformed data into a misleading empty result.
        if (!Array.isArray(result.observations))
          throw new Error(`Could not load ${title.toLowerCase()}.`);
        if (isActive)
          setSnapshot({
            scanId,
            kind,
            observations: result.observations,
            error: null,
          });
      } catch (error) {
        if (!isActive || controller.signal.aborted) return;
        setSnapshot({
          scanId,
          kind,
          observations: null,
          error: kind === "forms"
            ? (error?.status === 404 ? "forms.scanNotFound" : "forms.loadError")
            : error instanceof Error
              ? error.message
              : `Could not load ${title.toLowerCase()}.`,
        });
      }
    }

    void loadResult();
    return () => {
      // A late response from an earlier scan must not replace current evidence.
      isActive = false;
      controller.abort();
    };
  }, [scanId, kind, load, title]);

  if (!scanId) return null;
  const current =
    snapshot?.scanId === scanId && snapshot.kind === kind ? snapshot : null;

  const isForms = kind === "forms";
  const heading = isForms ? t("forms.title") : title;

  return (
    <div className="observation-card">
      {!current || current.error ? (
        <section aria-label={isForms ? t("forms.result") : `${title} result`}>
          <h2>{heading}</h2>
          <p role={current?.error ? "alert" : "status"}>
            {isForms
              ? t(current?.error ?? "forms.loading")
              : current?.error || `Loading ${title.toLowerCase()}...`}
          </p>
        </section>
      ) : (
        <View observations={current.observations} />
      )}
    </div>
  );
}
