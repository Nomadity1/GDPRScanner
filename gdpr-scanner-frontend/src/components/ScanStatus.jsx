import { useEffect, useState } from "react";
import { cancelScan, getScanStatus } from "../api/scanApi";
import { createScanHubConnection } from "../api/signalRClient";

const phaseMessages = {
  StartingBrowser: "Starting browser...",
  Baseline: "Inspecting cookies and network requests...",
  ConsentDetection: "Looking for a consent banner...",
  PolicyLinkDetection: "Looking for a privacy-policy link...",
  Reject: "Testing Reject...",
  Accept: "Testing Accept...",
  StartingPolicyBrowser: "Starting browser for the privacy policy...",
  RetrievingPolicy: "Retrieving the privacy policy...",
  AnalysingPolicy: "Analysing the privacy policy...",
  ClosingBrowser: "Closing browser...",
  SavingResults: "Saving scan results...",
};

function formatElapsed(seconds) {
  const whole = Math.max(0, Math.floor(seconds));
  return whole < 60 ? `${whole} s` : `${Math.floor(whole / 60)} min ${String(whole % 60).padStart(2, "0")} s`;
}

const finishedStatuses = new Set(["Completed", "Failed", "Cancelled"]);

// Late notifications or HTTP responses must not undo a final status or an accepted cancellation.
function mergeSnapshot(previous, scanId, values) {
  const current = previous?.scanId === scanId ? previous : { scanId };
  const olderRevision = typeof values.revision === "number" && typeof current.revision === "number"
    && values.revision < current.revision;
  const backwardsStatus = values.status && (
    (finishedStatuses.has(current.status) && values.status !== current.status)
    || (current.status === "Cancelling" && ["Queued", "Running"].includes(values.status)));
  if (olderRevision || backwardsStatus) {
    // Connection information can still change after a scan finishes; stale progress cannot.
    const connectionValues = Object.fromEntries(Object.entries(values)
      .filter(([key]) => key === "connectionState" || key === "connectionError"));
    return { ...current, ...connectionValues };
  }
  const receivedAt = typeof values.elapsedSeconds === "number" ? Date.now() : current.receivedAt;
  let elapsedSeconds = values.elapsedSeconds ?? current.elapsedSeconds;
  if (["Running", "Cancelling"].includes(values.status)
    && typeof values.elapsedSeconds === "number" && typeof current.elapsedSeconds === "number"
    && typeof current.receivedAt === "number") {
    // Two snapshots of the same phase can arrive out of order without changing revision.
    elapsedSeconds = Math.max(values.elapsedSeconds,
      current.elapsedSeconds + Math.max(0, receivedAt - current.receivedAt) / 1000);
  }
  return { ...current, ...values, elapsedSeconds, receivedAt };
}

export default function ScanStatus({ scanId, children }) {
  const [snapshot, setSnapshot] = useState(null);
  const [cancelRequest, setCancelRequest] = useState(null);
  const currentStatus = snapshot?.scanId === scanId ? snapshot.status : null;
  const [clockNow, setClockNow] = useState(() => Date.now());

  // Tick only during processing. Queued time is separate, and finished scans keep their final duration.
  useEffect(() => {
    if (!["Running", "Cancelling"].includes(currentStatus)) return;
    const timer = setInterval(() => setClockNow(Date.now()), 1000);
    return () => clearInterval(timer);
  }, [scanId, currentStatus]);

  // Recover the latest phase/status if a live update is missed, including during browser cleanup.
  useEffect(() => {
    if (!["Queued", "Running", "Cancelling"].includes(currentStatus)) return;
    let active = true;
    let timer;
    const delay = currentStatus === "Cancelling" ? 1000 : 3000;
    async function refresh() {
      try {
        const result = await getScanStatus(scanId);
        if (active) setSnapshot(previous => mergeSnapshot(previous, scanId, result));
      } catch {
        // Keep the pending status and retry; never claim cleanup succeeded without confirmation.
      }
      if (active) timer = setTimeout(refresh, delay);
    }
    timer = setTimeout(refresh, delay);
    return () => { active = false; clearTimeout(timer); };
  }, [scanId, currentStatus]);

  async function handleCancel() {
    setCancelRequest({ scanId, pending: true });
    try {
      const result = await cancelScan(scanId);
      setSnapshot(previous => previous?.scanId === scanId
        ? mergeSnapshot(previous, scanId, result) : previous);
      setCancelRequest({ scanId, pending: false });
    } catch (error) {
      setCancelRequest({ scanId, pending: false, error: error.message });
    }
  }

  useEffect(() => {
    if (!scanId) return;

    const connection = createScanHubConnection();
    let isActive = true;
    let updateVersion = 0;
    let refreshVersion = 0;

    function updateView(values) {
      if (!isActive) return;
      setSnapshot(previous => mergeSnapshot(previous, scanId, values));
    }

    function handleStatusChanged(update) {
      if (!isActive || update.scanId.toLowerCase() !== scanId.toLowerCase())
        return;
      updateVersion++;
      updateView(update);
    }

    async function subscribeAndRefresh() {
      const refresh = ++refreshVersion;
      await connection.invoke("SubscribeToScan", scanId);
      if (!isActive || refresh !== refreshVersion) return;

      updateView({ connectionState: "Connected", connectionError: null });
      const version = updateVersion;
      const current = await getScanStatus(scanId);

      // Do not let an older HTTP response overwrite a newer live update.
      if (isActive && refresh === refreshVersion && version === updateVersion) {
        updateView(current);
      }
    }

    function showError(error) {
      updateView({
        connectionError:
          error instanceof Error
            ? error.message
            : "Could not receive scan updates.",
      });
    }

    // Register all handlers before starting the connection.
    connection.on("ScanStatusChanged", handleStatusChanged);
    connection.onreconnecting(() => {
      refreshVersion++;
      updateView({ connectionState: "Reconnecting", connectionError: null });
    });
    connection.onreconnected(() => {
      if (isActive) subscribeAndRefresh().catch(showError);
    });
    connection.onclose(() => {
      refreshVersion++;
      updateView({
        connectionState: "Disconnected",
        connectionError:
          "Live updates disconnected. Reload the page to reconnect.",
      });
    });

    async function start() {
      try {
        await connection.start();
        if (isActive) await subscribeAndRefresh();
      } catch (error) {
        // Expected when cleanup stops the connection mid-negotiation (StrictMode).
        if (isActive) showError(error);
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
  const { status, errorMessage, connectionError } = current;
  const connectionState = current.connectionState ?? "Connecting";
  const phaseMessage = phaseMessages[current.phase];
  const isProcessing = status === "Running" || status === "Cancelling";
  const elapsedSeconds = typeof current.elapsedSeconds === "number"
    ? current.elapsedSeconds + (isProcessing ? Math.max(0, clockNow - (current.receivedAt ?? clockNow)) / 1000 : 0)
    : null;

  const cancellationPending = currentStatus === "Cancelling"
    || (cancelRequest?.scanId === scanId && cancelRequest.pending);
  const cancellationError = cancelRequest?.scanId === scanId ? cancelRequest.error : null;
  const canCancel = status === "Queued" || status === "Running" || status === "Cancelling";

  let message = "Fetching scan status...";
  if (status === "Queued") message = "Waiting for the scan to start...";
  if (status === "Running") message = phaseMessage || "Scanning...";
  if (status === "Completed") message = "Scan completed.";
  if (status === "Cancelled") message = "Scan cancelled.";
  if (cancellationPending && !finishedStatuses.has(status)) message = "Cancelling scan...";
  if (status === "Failed")
    message = errorMessage || "The scan could not be completed.";

  return (
    <div className="scan-status" data-status={status}>
      <div className="scan-status-actions">
        <p className="scan-status-message" role={status === "Failed" ? "alert" : "status"}>{message}</p>
      </div>
      {status === "Cancelling" && phaseMessage && <p className="scan-progress-detail">{phaseMessage}</p>}
      {elapsedSeconds !== null && (
        <p className="scan-progress-time" role="timer" aria-label="Scan elapsed time" aria-live="off">
          {isProcessing ? "Elapsed" : "Duration"}: {formatElapsed(elapsedSeconds)}
        </p>
      )}
      {/* A separate row keeps the cancel button from moving with the status text. */}
      {canCancel && (
        <div className="scan-cancel-action">
          <button type="button" className="scan-cancel-button" onClick={handleCancel} disabled={cancellationPending}>
            {cancellationPending ? "Cancelling..." : "Cancel scan"}
          </button>
        </div>
      )}
      {cancellationError && !finishedStatuses.has(status) && <p role="alert">{cancellationError}</p>}
      {connectionState !== "Connected" && (
        <p>Live updates: {connectionState}...</p>
      )}
      {connectionError && <p role="alert">{connectionError}</p>}

      {/* Display result content only after the scan has completed. */}
      {status === "Completed" && children}
    </div>
  );
}
