import { render, screen } from "@testing-library/react";
import { expect, test, vi } from "vitest";
import { getCookieInformation } from "../api/scanApi";
import CookieInformationOverview from "./CookieInformationOverview";

vi.mock("../api/scanApi");

test.each([
  ["NotDetected", "Not detected"],
  ["CouldNotCheck", "Could not check"],
  [null, "Unavailable"],
])("shows the correct result when the detection status is %s", async (status, label) => {
  getCookieInformation.mockResolvedValue({
    cookieInformation: status ? { detectionStatus: status } : null,
  });

  render(<CookieInformationOverview scanId="scan" />);

  expect(await screen.findByText(label)).toBeInTheDocument();
  expect(screen.queryByRole("link")).not.toBeInTheDocument();
});

test("does not turn a non-web address into a clickable link", async () => {
  getCookieInformation.mockResolvedValue({
    cookieInformation: { detectionStatus: "Found", informationUrl: "javascript:void(0)" },
  });

  render(<CookieInformationOverview scanId="scan" />);

  expect(await screen.findByText("Found")).toBeInTheDocument();
  expect(screen.queryByRole("link")).not.toBeInTheDocument();
});

test("shows a separate message when the API request fails", async () => {
  getCookieInformation.mockRejectedValue(new Error("Network error"));

  render(<CookieInformationOverview scanId="scan" />);

  expect(await screen.findByRole("alert")).toHaveTextContent("Could not load the cookie information result.");
  expect(screen.queryByText("Not detected")).not.toBeInTheDocument();
});
