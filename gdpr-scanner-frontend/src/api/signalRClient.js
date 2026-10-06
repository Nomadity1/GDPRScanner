import * as signalR from "@microsoft/signalr";

const HUB_URL = "https://localhost:7059/hubs/scans";

export const scanHubConnection = new signalR.HubConnectionBuilder()
  .withUrl(HUB_URL)
  .withAutomaticReconnect()
  .build();

let connectionStartPromise = null;

export async function startScanHubConnection() {
  if (scanHubConnection.state === signalR.HubConnectionState.Connected) {
    return;
  }

  if (connectionStartPromise) {
    await connectionStartPromise;
    return;
  }

  connectionStartPromise = scanHubConnection.start();

  try {
    await connectionStartPromise;
  } finally {
    connectionStartPromise = null;
  }
}

export async function stopScanHubConnection() {
  if (
    scanHubConnection.state === signalR.HubConnectionState.Connected ||
    scanHubConnection.state === signalR.HubConnectionState.Reconnecting
  ) {
    await scanHubConnection.stop();
  }
}

export async function subscribeToScan(scanId) {
  await startScanHubConnection();

  if (scanHubConnection.state !== signalR.HubConnectionState.Connected) {
    throw new Error("SignalR connection is not ready.");
  }

  await scanHubConnection.invoke("SubscribeToScan", scanId);
}

export async function unsubscribeFromScan(scanId) {
  if (scanHubConnection.state !== signalR.HubConnectionState.Connected) {
    return;
  }

  await scanHubConnection.invoke("UnsubscribeFromScan", scanId);
}