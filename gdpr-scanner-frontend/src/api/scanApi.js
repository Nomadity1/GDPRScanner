// Service for interacting with the GDPR scan API
// - provides a function to start a scan for a given URL

export async function startScan(url) {
  // CHANGE TO THIS LATER:
  // const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;
  const API_BASE_URL = "https://localhost:7059/api";
  const response = await fetch(`${API_BASE_URL}/scans`, {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
    },
    body: JSON.stringify({
      url: url,
    }),
  });

  if (!response.ok) {
    const message = await response.text();

    throw new Error(message || "Could not start scan.");
  }

  return await response.json();
}

// Fetch the current status for an existing scan.
export async function getScanStatus(scanId) {
  const API_BASE_URL = "https://localhost:7059/api";

  const response = await fetch(
    `${API_BASE_URL}/scans/${scanId}/status`,
  );

  if (!response.ok) {
    const message = await response.text();

    throw new Error(message || "Could not fetch scan status.");
  }

  return await response.json();
}
