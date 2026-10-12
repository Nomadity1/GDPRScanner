import { useEffect, useState } from "react";
import { getScanStatus } from "../api/scanApi";
import { createScanHubConnection } from "../api/signalRClient";

export default function ScanStatus({ scanId, children }) {
  const [snapshot, setSnapshot] = useState(null);

  useEffect(() => {
    if (!scanId) return;

    const connection = createScanHubConnection();
    let isActive = true;
    let updateVersion = 0;
    let refreshVersion = 0;

    function updateView(values) {
      if (!isActive) return;
      setSnapshot((previous) => ({
        ...(previous?.scanId === scanId ? previous : { scanId }),
        ...values,
      }));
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

  let message = "Fetching scan status...";
  if (status === "Queued") message = "Waiting for the scan to start...";
  if (status === "Running") message = "Scanning...";
  if (status === "Completed") message = "Scan completed.";
  if (status === "Failed")
    message = errorMessage || "The scan could not be completed.";

  return (
    <div className="scan-status" data-status={status}>
      <p role={status === "Failed" ? "alert" : "status"}>{message}</p>
      {connectionState !== "Connected" && (
        <p>Live updates: {connectionState}...</p>
      )}
      {connectionError && <p role="alert">{connectionError}</p>}

      {/* Display result content only after the scan has completed. */}
      {status === "Completed" && children}
    </div>
  );
}
