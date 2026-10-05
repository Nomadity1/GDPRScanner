// Service for interacting with the GDPR scan API
// - provides a function to start a scan for a given URL

export default async function startScan(url) {
  // CHANGE TO THIS LATER:
  // const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;

  // export async function startScan(url) {
  // const response = await fetch(
  //     `${API_BASE_URL}/api/scans`,
  //     {
  //         method: "POST",
  //         headers: {
  //             "Content-Type": "application/json"
  //         },
  //         body: JSON.stringify({
  //             url: url
  //         })
  //     }
  // );

  const response = await fetch("/api/scan", {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
    },
    body: JSON.stringify({ url }),
  });

  if (!response.ok) {
    const message = await response.text();

    throw new Error(message || "Could not start scan.");
  }

  return await response.json();
}
