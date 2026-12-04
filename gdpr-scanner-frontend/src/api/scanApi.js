// Service for interacting with the GDPR scan API
// - provides a function to start a scan for a given URL

export async function startScan(url) {
  const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;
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

// Cancel the backend job. Aborting a fetch alone would leave the scan running.
export async function cancelScan(scanId) {
  const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;
  const response = await fetch(
    `${API_BASE_URL}/scans/${encodeURIComponent(scanId)}/cancel`,
    {
      method: "POST",
    },
  );
  if (!response.ok) {
    throw new Error(
      response.status === 404
        ? "The scan could not be found."
        : "Could not cancel the scan. Please try again.",
    );
  }
  return await response.json();
}

// Fetch the current status for an existing scan.
export async function getScanStatus(scanId) {
  const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;

  const controller = new AbortController();
  // A stalled HTTP request must not leave the UI claiming the scan is still running.
  const timeout = setTimeout(() => controller.abort(), 10000);
  try {
    const response = await fetch(
      `${API_BASE_URL}/scans/${encodeURIComponent(scanId)}/status`,
      { signal: controller.signal },
    );
    if (!response.ok) {
      // Preserve the status for presentation without exposing raw JSON or Azure error HTML.
      throw Object.assign(new Error("Could not fetch scan status."), {
        status: response.status,
      });
    }
    return await response.json();
  } finally {
    clearTimeout(timeout);
  }
}

// ---------- PRIVACY POLICY OBSERVATIONS ----------

// Fetch scan metadata and the stored privacy-policy result.
export async function getPrivacyPolicyResult(scanId, signal) {
  const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;

  const response = await fetch(
    `${API_BASE_URL}/scans/${encodeURIComponent(scanId)}/privacy-policy`,
    { signal },
  );

  if (!response.ok) {
    if (response.status === 404) {
      throw new Error("The scan could not be found.");
    }

    throw new Error("Could not load the privacy-policy result.");
  }

  return await response.json();
}

// ---------- COOKIES AND NETWORK OBSERVATIONS ----------

// Fetch scan metadata and the stored cookie observations
export async function getCookieObservations(scanId, signal) {
  const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;

  const response = await fetch(
    `${API_BASE_URL}/scans/${encodeURIComponent(scanId)}/cookies`,
    { signal },
  );

  if (!response.ok) {
    if (response.status === 404) {
      throw new Error("The scan could not be found.");
    }

    throw new Error("Could not load the cookie observations.");
  }

  return await response.json();
}

// Fetch scan metadata and the stored network observations
export async function getNetworkObservations(scanId, signal) {
  const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;

  const response = await fetch(
    `${API_BASE_URL}/scans/${encodeURIComponent(scanId)}/network`,
    { signal },
  );

  if (!response.ok) {
    if (response.status === 404) {
      throw new Error("The scan could not be found.");
    }

    throw new Error("Could not load the network observations.");
  }

  return await response.json();
}

// ---------- FORM OBSERVATIONS ----------

// Fetch scan metadata and the stored form observations
export async function getFormObservations(scanId, signal) {
  const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;

  const response = await fetch(
    `${API_BASE_URL}/scans/${encodeURIComponent(scanId)}/forms`,
    { signal },
  );

  if (!response.ok) {
    const message = response.status === 404
      ? "The scan could not be found."
      : "Could not load the form observations.";
    throw Object.assign(new Error(message), { status: response.status });
  }

  return await response.json();
}

// ---------- CONSENT EVIDENCE ----------

// Fetch the consent comparison; return null when it is not available yet
// This request never starts a new scan
export async function getConsentComparison(scanId, signal) {
  const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;
  const response = await fetch(
    `${API_BASE_URL}/scans/${scanId}/consent-comparison`,
    { signal },
  );

  if (response.status === 404) {
    return null;
  }

  if (!response.ok) {
    throw new Error(`Could not load consent comparison (${response.status}).`);
  }

  return response.json();
}

// Fetch the consent result for an existing scan
export async function getConsentResult(scanId, signal) {
  const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;
  const response = await fetch(
    `${API_BASE_URL}/scans/${encodeURIComponent(scanId)}/consent`,
    { signal },
  );

  if (!response.ok) {
    if (response.status === 404)
      throw new Error("The scan could not be found.");
    throw new Error("Could not load the consent result.");
  }

  return await response.json();
}
// Fetch saved Accept evidence and differences without repeating the interaction
export async function getAcceptResult(scanId, signal) {
  const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;
  const response = await fetch(
    `${API_BASE_URL}/scans/${encodeURIComponent(scanId)}/accept`,
    { signal },
  );
  if (!response.ok) {
    if (response.status === 404)
      throw new Error("The scan could not be found.");
    throw new Error("Could not load the Accept result.");
  }
  return await response.json();
}

// Fetch saved Reject evidence and differences without repeating the interaction.
export async function getRejectResult(scanId, signal) {
  const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;
  const response = await fetch(
    `${API_BASE_URL}/scans/${encodeURIComponent(scanId)}/reject`,
    { signal },
  );
  if (!response.ok) {
    if (response.status === 404)
      throw new Error("The scan could not be found.");
    throw new Error("Could not load the Reject result.");
  }
  return await response.json();
}

// Fetch findings for consent comparisons
export async function getConsentComparisonFindings(scanId, signal) {
  const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;
  const response = await fetch(
    `${API_BASE_URL}/scans/${encodeURIComponent(scanId)}/consent-findings`,
    { signal },
  );

  if (!response.ok) {
    if (response.status === 404)
      throw new Error("The scan could not be found.");
    throw new Error("Could not load the consent comparison findings.");
  }

  return await response.json();
}

// Read the saved third-party summary without starting another scan.
export async function getThirdPartyServices(scanId, signal) {
  const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;
  const response = await fetch(
    `${API_BASE_URL}/scans/${encodeURIComponent(scanId)}/third-parties`, { signal },
  );
  if (!response.ok) {
    if (response.status === 404) throw new Error("The scan could not be found.");
    throw new Error("Could not load the third-party summary.");
  }
  return await response.json();
}

// Read the saved cookie information independently of the privacy policy result.
export async function getCookieInformation(scanId, signal) {
  const API_BASE_URL = import.meta.env.VITE_API_BASE_URL;
  const response = await fetch(
    `${API_BASE_URL}/scans/${encodeURIComponent(scanId)}/cookie-information`,
    { signal },
  );
  if (!response.ok) throw new Error("Could not load the cookie information result.");
  return await response.json();
}
