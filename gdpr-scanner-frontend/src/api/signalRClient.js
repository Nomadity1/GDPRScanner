import * as signalR from "@microsoft/signalr";

export function createScanHubConnection() {
  const apiBaseUrl = import.meta.env.VITE_API_BASE_URL;
  const hubUrl = new URL("/hubs/scans", apiBaseUrl).href;

  return new signalR.HubConnectionBuilder()
    .withUrl(hubUrl)
    .withAutomaticReconnect()
    .build();
}