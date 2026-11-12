import { fireEvent, render, screen, within } from "@testing-library/react";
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
  const title = "The banner appears to treat continued use as consent";
  const matchedText = "Om du fortsätter att använda denna webbplats kommer vi att anta att du godkänner detta.";
  api.getConsentComparisonFindings.mockResolvedValue([
    {
      ruleId: "CONSENT-BANNER-001",
      title,
      description: "Review the banner wording.",
      type: "ManualReviewRequired",
      supportingObservationIds: ["banner-1"],
      evidence: [{ observationId: "banner-1", kind: "ConsentBanner", matchedText }],
    },
    {
      ruleId: "CONSENT-REQUEST-004",
      title: "Third-party requests observed before consent",
      description: "Review the network requests.",
      type: "ManualReviewRequired",
      supportingObservationIds: [],
    },
  ]);
  api.getConsentResult.mockResolvedValue({ consent: null });
  api.getThirdPartyServices.mockResolvedValue({ observations: null });

  render(<TrackingOverview scanId="partial" />);

  const table = within(await screen.findByRole("table", { name: "Cookie counts by visitor choice" }));
  expect(table.getByRole("rowheader", { name: "Before the visitor chose" }).nextElementSibling).toHaveTextContent(/^0$/);
  expect(table.getAllByText("Not measured")).toHaveLength(2);
  expect(table.getByText("0").closest("details")).toBeNull();
  const rejectRow = within(table.getByRole("row", { name: /After the visitor said no/ }));
  expect(rejectRow.getByText("The scanner could not find a usable way to reject cookies.")).toBeVisible();
  const acceptRow = within(table.getByRole("row", { name: /After the visitor said yes/ }));
  expect(acceptRow.getByText("The result for this step is unavailable.")).toBeVisible();
  expect(await screen.findByText("No link to cookie information was detected on the scanned page.")).toBeVisible();
  expect(await screen.findByText("External connections could not be checked.")).toBeVisible();

  const heading = await screen.findByRole("heading", { name: title });
  expect(heading).toBeVisible();
  expect(screen.getByText(matchedText)).not.toBeVisible();
  fireEvent.click(screen.getByText("Read the banner text"));
  expect(screen.getByText(matchedText)).toBeVisible();
  expect(screen.getAllByText(title)).toHaveLength(1);
  const comparisons = screen.getByText("Technical details").parentElement;
  expect(comparisons).not.toHaveAttribute("open");
  expect(within(comparisons).getByText("Third-party requests observed before consent")).not.toBeVisible();
  expect(api.getConsentComparisonFindings).toHaveBeenCalledExactlyOnceWith("partial", expect.any(AbortSignal));
});

test("explains missing accept and reject controls once", async () => {
  api.getCookieObservations.mockResolvedValue({ observations: [] });
  api.getNetworkObservations.mockResolvedValue({ observations: [] });
  api.getRejectResult.mockResolvedValue({ reject: { status: "SettingsUnsupported" } });
  api.getAcceptResult.mockResolvedValue({ accept: { status: "ControlMissing" } });
  api.getCookieInformation.mockResolvedValue({ cookieInformation: { detectionStatus: "NotDetected" } });
  api.getConsentComparisonFindings.mockResolvedValue([]);
  api.getConsentResult.mockResolvedValue({ consent: null });
  api.getThirdPartyServices.mockResolvedValue({ observations: [] });

  render(<TrackingOverview scanId="no-controls" />);

  const table = within(await screen.findByRole("table", { name: "Cookie counts by visitor choice" }));
  expect(table.getAllByRole("rowheader")).toHaveLength(2);
  const afterRow = within(table.getByRole("row", { name: /After accepting or rejecting/ }));
  expect(afterRow.getByText("Not measured")).toBeVisible();
  expect(afterRow.getByText("The scanner found no clear way to accept or reject.")).toBeVisible();
  expect(await screen.findByText("No link to cookie information was detected on the scanned page.")).toBeVisible();
});
