import { render, screen, within } from "@testing-library/react";
import { expect, test, vi } from "vitest";
import * as api from "../api/scanApi";
import TrackingOverview from "./TrackingOverview";

vi.mock("../api/scanApi");

test("distinguishes a completed empty measurement from missing or failed measurements", async () => {
  api.getCookieObservations.mockResolvedValue({ observations: [] });
  api.getNetworkObservations.mockRejectedValue(new Error("Unavailable"));
  api.getRejectResult.mockResolvedValue({ reject: { status: "ControlMissing", cookies: [] } });
  api.getAcceptResult.mockRejectedValue(new Error("Unavailable"));
  api.getCookieInformation.mockResolvedValue({ cookieInformation: { detectionStatus: "NotDetected" } });
  api.getConsentComparisonFindings.mockResolvedValue([]);
  api.getConsentResult.mockResolvedValue({ consent: null });
  api.getThirdPartyServices.mockResolvedValue({ observations: null });

  render(<TrackingOverview scanId="partial" />);

  const table = within(await screen.findByRole("table", { name: "Cookie counts by visitor choice" }));
  expect(table.getByRole("rowheader", { name: "Before the visitor chose" }).nextElementSibling).toHaveTextContent(/^0$/);
  expect(table.getAllByText("No measurement available")).toHaveLength(2);
  expect(table.getByText("0").closest("details")).toBeNull();
  expect(table.getAllByText("No measurement available").every(cell => !cell.querySelector("details"))).toBe(true);
  expect(screen.getByText(/The scanner has no cookie measurement for “No”/)).toBeVisible();
  expect(screen.getByText("No link to cookie information was detected on the scanned page.")).toBeVisible();
  expect(screen.queryByText(/The scanner observed requests to/)).not.toBeInTheDocument();
});
