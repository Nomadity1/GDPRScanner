import { useEffect, useState } from "react";
import { getScanStatus } from "../api/scanApi";
import {
  scanHubConnection,
  startScanHubConnection,
  stopScanHubConnection,
  subscribeToScan,
  unsubscribeFromScan,
} from "../api/signalRClient";

export default function ScanStatus({ scanId }) {
  const [status, setStatus] = useState(null);
  const [errorMessage, setErrorMessage] = useState(null);
  const [connectionError, setConnectionError] = useState(null);

  useEffect(() => {
    if (!scanId) {
      return;
    }

    let isActive = true;

    async function connectAndSubscribe() {
      try {
        setConnectionError(null);

        // Listen before subscribing so no update is missed.
        scanHubConnection.on("ScanStatusChanged", handleStatusChanged);

        await startScanHubConnection();
        await subscribeToScan(scanId);
        // Fetch the current status in case an update was missed
        // before the SignalR subscription was completed.
        const currentStatus = await getScanStatus(scanId);

        if (isActive) {
          setStatus(currentStatus.status);
          setErrorMessage(currentStatus.errorMessage ?? null);
        }
      } catch (error) {
        if (isActive) {
          setConnectionError(
            error instanceof Error
              ? error.message
              : "Could not connect to scan updates.",
          );
        }
      }
    }

    function handleStatusChanged(update) {
      // Ignore updates belonging to another scan.
      if (update.scanId !== scanId) {
        return;
      }

      if (!isActive) {
        return;
      }

      setStatus(update.status);
      setErrorMessage(update.errorMessage ?? null);
    }

    connectAndSubscribe();

    return () => {
      isActive = false;

      // Remove this component's event handler.
      scanHubConnection.off("ScanStatusChanged", handleStatusChanged);

      // Leave the current scan group and close the connection.
      unsubscribeFromScan(scanId).catch(() => {});
      stopScanHubConnection().catch(() => {});
    };
  }, [scanId]);

  if (!scanId) {
    return null;
  }

  if (connectionError) {
    return <p role="alert">{connectionError}</p>;
  }

  if (!status) {
    return <p>Connecting to scan updates...</p>;
  }

  if (status === "Queued") {
    return <p>Waiting for the scan to start...</p>;
  }

  if (status === "Running") {
    return <p>Scanning...</p>;
  }

  if (status === "Completed") {
    return <p>Scan completed.</p>;
  }

  if (status === "Failed") {
    return (
      <p role="alert">{errorMessage ?? "The scan could not be completed."}</p>
    );
  }

  return <p>Current status: {status}</p>;
}
