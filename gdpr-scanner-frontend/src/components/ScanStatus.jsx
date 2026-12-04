import { useEffect, useRef, useState } from "react";
import { useTranslation } from "react-i18next";
import { cancelScan, getScanStatus } from "../api/scanApi";
import { createScanHubConnection } from "../api/signalRClient";

function formatElapsed(seconds) {
  const whole = Math.max(0, Math.floor(seconds));
  return whole < 60
    ? `${whole} s`
    : `${Math.floor(whole / 60)} min ${String(whole % 60).padStart(2, "0")} s`;
}

const finishedStatuses = new Set(["Completed", "Failed", "Cancelled"]);

// Late notifications or HTTP responses must not undo a final status or an accepted cancellation.
function mergeSnapshot(previous, scanId, values) {
  const current = previous?.scanId === scanId ? previous : { scanId };
  const olderRevision =
    typeof values.revision === "number" &&
    typeof current.revision === "number" &&
    values.revision < current.revision;
  const backwardsStatus =
    values.status &&
    ((finishedStatuses.has(current.status) &&
      values.status !== current.status) ||
      (current.status === "Cancelling" &&
        ["Queued", "Running"].includes(values.status)));
  if (olderRevision || backwardsStatus) {
    // Connection information can still change after a scan finishes; stale progress cannot.
    const connectionValues = Object.fromEntries(
      Object.entries(values).filter(
        ([key]) => key === "connectionState" || key === "statusUnknown" || key === "statusIssue",
      ),
    );
    return { ...current, ...connectionValues };
  }
  const receivedAt =
    typeof values.elapsedSeconds === "number" ? Date.now() : current.receivedAt;
  let elapsedSeconds = values.elapsedSeconds ?? current.elapsedSeconds;
  if (
    !current.statusUnknown &&
    ["Running", "Cancelling"].includes(values.status) &&
    typeof values.elapsedSeconds === "number" &&
    typeof current.elapsedSeconds === "number" &&
    typeof current.receivedAt === "number"
  ) {
    // Two snapshots of the same phase can arrive out of order without changing revision.
    elapsedSeconds = Math.max(
      values.elapsedSeconds,
      current.elapsedSeconds +
        Math.max(0, receivedAt - current.receivedAt) / 1000,
    );
  }
  return { ...current, ...values, elapsedSeconds, receivedAt };
}

export default function ScanStatus({ scanId, children }) {
  const { t } = useTranslation();
  const [snapshot, setSnapshot] = useState(null);
  const [cancelRequest, setCancelRequest] = useState(null);
  const currentStatus = snapshot?.scanId === scanId ? snapshot.status : null;
  const [clockNow, setClockNow] = useState(() => Date.now());
  const observationVersion = useRef(0);
  const statusUnknown = snapshot?.scanId === scanId && snapshot.statusUnknown &&
    !finishedStatuses.has(currentStatus);

  // Tick only during processing. Queued time is separate, and finished scans keep their final duration.
  useEffect(() => {
    if (statusUnknown || !["Running", "Cancelling"].includes(currentStatus)) return;
    const timer = setInterval(() => setClockNow(Date.now()), 1000);
    return () => clearInterval(timer);
  }, [scanId, currentStatus, statusUnknown]);

  // Recover the latest phase/status if a live update is missed, including during browser cleanup.
  useEffect(() => {
    // Poll even if the initial live connection or initial status request failed.
    if (!scanId || finishedStatuses.has(currentStatus)) return;
    let active = true;
    let timer;
    const delay = currentStatus === "Cancelling" ? 1000 : 3000;
    async function refresh() {
      const version = observationVersion.current;
      try {
        const result = await getScanStatus(scanId);
        if (active && version === observationVersion.current) {
          observationVersion.current++;
          setSnapshot((previous) => mergeSnapshot(previous, scanId, {
            ...result, statusUnknown: false, statusIssue: null,
          }));
        }
      } catch (error) {
        if (active && version === observationVersion.current) {
          observationVersion.current++;
          setSnapshot((previous) => mergeSnapshot(previous, scanId, {
            statusUnknown: true,
            statusIssue: error.status === 404 ? "missing" : "unavailable",
          }));
        }
      }
      if (active) timer = setTimeout(refresh, delay);
    }
    timer = setTimeout(refresh, delay);
    return () => {
      active = false;
      clearTimeout(timer);
    };
  }, [scanId, currentStatus]);

  async function handleCancel() {
    setCancelRequest({ scanId, pending: true });
    try {
      const result = await cancelScan(scanId);
      setSnapshot((previous) =>
        previous?.scanId === scanId
          ? mergeSnapshot(previous, scanId, result)
          : previous,
      );
      setCancelRequest({ scanId, pending: false });
    } catch (error) {
      setCancelRequest({ scanId, pending: false, error: error.message });
    }
  }

  useEffect(() => {
    if (!scanId) return;

    const connection = createScanHubConnection();
    let isActive = true;
    let refreshVersion = 0;

    function updateView(values) {
      if (!isActive) return;
      setSnapshot((previous) => mergeSnapshot(previous, scanId, values));
    }

    function handleStatusChanged(update) {
      if (!isActive || update.scanId.toLowerCase() !== scanId.toLowerCase())
        return;
      observationVersion.current++;
      updateView({ ...update, statusUnknown: false, statusIssue: null });
    }

    async function subscribeAndRefresh() {
      const refresh = ++refreshVersion;
      await connection.invoke("SubscribeToScan", scanId);
      if (!isActive || refresh !== refreshVersion) return;

      updateView({ connectionState: "Connected" });
      const version = observationVersion.current;
      try {
        const current = await getScanStatus(scanId);
        // A late HTTP response or error must not undo newer confirmed progress.
        if (isActive && refresh === refreshVersion &&
            version === observationVersion.current) {
          observationVersion.current++;
          updateView({ ...current, statusUnknown: false, statusIssue: null });
        }
      } catch (error) {
        if (isActive && refresh === refreshVersion &&
            version === observationVersion.current) {
          observationVersion.current++;
          updateView({
            statusUnknown: true,
            statusIssue: error.status === 404 ? "missing" : "unavailable",
          });
        }
      }
    }

    function showError() {
      updateView({ connectionState: "Disconnected" });
      // HTTP polling can still confirm progress when the live connection fails.
      setSnapshot((previous) => {
        if (!isActive) return previous;
        const hasStatus = previous?.scanId === scanId && previous.status;
        return mergeSnapshot(previous, scanId,
          hasStatus ? {} : { statusUnknown: true, statusIssue: "unavailable" });
      });
    }

    // Register all handlers before starting the connection.
    connection.on("ScanStatusChanged", handleStatusChanged);
    connection.onreconnecting(() => {
      refreshVersion++;
      updateView({ connectionState: "Reconnecting", statusUnknown: true });
    });
    connection.onreconnected(() => {
      if (isActive) subscribeAndRefresh().catch(showError);
    });
    connection.onclose(() => {
      refreshVersion++;
      updateView({
        connectionState: "Disconnected",
        statusUnknown: true,
      });
    });

    async function start() {
      try {
        await connection.start();
        if (isActive) await subscribeAndRefresh();
      } catch {
        // Expected when cleanup stops the connection mid-negotiation (StrictMode).
        if (isActive) showError();
      }
    }

    const startPromise = start();

    return () => {
      isActive = false;
      refreshVersion++;
      connection.off("ScanStatusChanged", handleStatusChanged);
      // Stopping this private connection also removes its server group membership.
      // A new effect gets a new connection, including in React StrictMode.
      // Wait for start to settle so SignalR doesn't log a negotiation error.
      void startPromise.then(() => connection.stop()).catch(() => {});
    };
  }, [scanId]);

  if (!scanId) return null;

  const current = snapshot?.scanId === scanId ? snapshot : {};
  const { status, errorMessage } = current;
  const connectionState = current.connectionState ?? "Connecting";
  const phaseMessage = current.phase
    ? t(`scan.phase.${current.phase}`, { defaultValue: "" })
    : "";
  const isProcessing = status === "Running" || status === "Cancelling";
  const elapsedSeconds =
    typeof current.elapsedSeconds === "number"
      ? current.elapsedSeconds +
        (isProcessing && !statusUnknown
          ? Math.max(0, clockNow - (current.receivedAt ?? clockNow)) / 1000
          : 0)
      : null;

  const cancellationPending =
    currentStatus === "Cancelling" ||
    (cancelRequest?.scanId === scanId && cancelRequest.pending);
  const cancellationError =
    cancelRequest?.scanId === scanId ? cancelRequest.error : null;
  const canCancel =
    status === "Queued" || status === "Running" || status === "Cancelling";

  let message = t(`scan.status.${status ?? "fetching"}`, {
    defaultValue: t("scan.status.fetching"),
  });
  if (status === "Running" && phaseMessage) message = phaseMessage;
  if (cancellationPending && !finishedStatuses.has(status))
    message = t("scan.status.Cancelling");
  if (status === "Failed" && errorMessage) {
    message = errorMessage.trim() === "The scan exceeded the time limit."
      ? t("scan.error.timeLimit") : errorMessage;
  }

  if (statusUnknown) {
    message = t(current.statusIssue === "missing"
      ? "scan.status.missing" : "scan.status.unknown");
  }

  return (
    <div className="scan-status" data-status={status}>
      <div className="scan-status-actions">
        <p
          className="scan-status-message"
          role={status === "Failed" || statusUnknown ? "alert" : "status"}
        >
          {message}
        </p>
      </div>
      {status === "Cancelling" && !statusUnknown && phaseMessage && (
        <p className="scan-progress-detail">{phaseMessage}</p>
      )}
      {elapsedSeconds !== null && (
        <p
          className="scan-progress-time"
          role="timer"
          aria-label={t("scan.timeLabel")}
          aria-live="off"
        >
          {t(statusUnknown ? "scan.timePaused" : isProcessing ? "scan.elapsed" : "scan.duration", {
            time: formatElapsed(elapsedSeconds),
          })}
        </p>
      )}
      {/* A separate row keeps the cancel button from moving with the status text. */}
      {canCancel && (
        <div className="scan-cancel-action">
          <button
            type="button"
            className="scan-cancel-button"
            onClick={handleCancel}
            disabled={cancellationPending}
          >
            {t(cancellationPending ? "scan.cancelling" : "scan.cancel")}
          </button>
        </div>
      )}
      {cancellationError && !finishedStatuses.has(status) && (
        <p role="alert">{cancellationError}</p>
      )}
      {!finishedStatuses.has(status) && connectionState !== "Connected" && (
        <p>{t(!statusUnknown && status
          ? "scan.live.polling" : `scan.live.${connectionState}`)}</p>
      )}

      {/* Display result content only after the scan has completed. */}
      {status === "Completed" && children}
    </div>
  );
}
