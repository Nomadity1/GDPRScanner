import * as signalR from "@microsoft/signalr";

// Each mounted scan subscription owns its connection and cleanup.
export function createScanHubConnection() {
  return new signalR.HubConnectionBuilder()
    .withUrl("https://localhost:7059/hubs/scans")
    .withAutomaticReconnect()
    .build();
}
