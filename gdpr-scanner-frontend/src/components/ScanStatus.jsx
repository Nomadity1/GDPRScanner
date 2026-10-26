import { useEffect, useState } from "react";
import { cancelScan, getScanStatus } from "../api/scanApi";
import { createScanHubConnection } from "../api/signalRClient";

const finishedStatuses = new Set(["Completed", "Failed", "Cancelled"]);

// Late notifications or HTTP responses must not undo a final status or an accepted cancellation.
function mergeSnapshot(previous, scanId, values) {
  const current = previous?.scanId === scanId ? previous : { scanId };
  if (values.status && (finishedStatuses.has(current.status)
    || (current.status === "Cancelling" && ["Queued", "Running"].includes(values.status)))) {
    const { status: ignoredStatus, errorMessage: ignoredError, ...connectionValues } = values;
    void ignoredStatus;
    void ignoredError;
    return { ...current, ...connectionValues };
  }
  return { ...current, ...values };
}

export default function ScanStatus({ scanId, children }) {
  const [snapshot, setSnapshot] = useState(null);
  const [cancelRequest, setCancelRequest] = useState(null);
  const currentStatus = snapshot?.scanId === scanId ? snapshot.status : null;

  // Keep checking accepted cancellations even if SignalR disconnects during browser cleanup.
  useEffect(() => {
    if (currentStatus !== "Cancelling") return;
    let active = true;
    let timer;
    async function refresh() {
      try {
        const result = await getScanStatus(scanId);
        if (active) setSnapshot(previous => mergeSnapshot(previous, scanId, result));
      } catch {
        // Keep the pending status and retry; never claim cleanup succeeded without confirmation.
      }
      if (active) timer = setTimeout(refresh, 1000);
    }
    timer = setTimeout(refresh, 1000);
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
      updateView({ status: update.status, errorMessage: update.errorMessage });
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
        updateView({
          status: current.status,
          errorMessage: current.errorMessage,
        });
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
        showError(error);
      }
    }

    void start();

    return () => {
      isActive = false;
      refreshVersion++;
      connection.off("ScanStatusChanged", handleStatusChanged);
      // Stopping this private connection also removes its server group membership.
      // A new effect gets a new connection, including in React StrictMode.
      void connection.stop().catch(() => {});
    };
  }, [scanId]);

  if (!scanId) return null;

  const current = snapshot?.scanId === scanId ? snapshot : {};
  const { status, errorMessage, connectionError } = current;
  const connectionState = current.connectionState ?? "Connecting";

  const cancellationPending = currentStatus === "Cancelling"
    || (cancelRequest?.scanId === scanId && cancelRequest.pending);
  const cancellationError = cancelRequest?.scanId === scanId ? cancelRequest.error : null;
  const canCancel = status === "Queued" || status === "Running" || status === "Cancelling";

  let message = "Fetching scan status...";
  if (status === "Queued") message = "Waiting for the scan to start...";
  if (status === "Running") message = "Scanning...";
  if (status === "Completed") message = "Scan completed.";
  if (status === "Cancelled") message = "Scan cancelled.";
  if (cancellationPending && !finishedStatuses.has(status)) message = "Cancelling scan...";
  if (status === "Failed")
    message = errorMessage || "The scan could not be completed.";

  return (
    <div className="scan-status" data-status={status}>
      <div className="scan-status-actions">
      <p className="scan-status-message" role={status === "Failed" ? "alert" : "status"}>{message}</p>
      {canCancel && (
        <button type="button" className="scan-cancel-button" onClick={handleCancel} disabled={cancellationPending}>
          {cancellationPending ? "Cancelling..." : "Cancel scan"}
        </button>
      )}
      </div>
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
