import { fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import NetworkMeasurements from "./NetworkMeasurements";

test("distinguishes measured zero from missing and failed scenarios without exposing stale requests", () => {
  render(<NetworkMeasurements before={[]} reject={{ status: "ControlMissing", networkRequests: [] }}
    accept={{ status: "ObservationFailed", networkRequests: [{ id: "stale", domain: "stale.example" }],
      acceptanceMethod: "DirectControl", errorMessage: "The observation window failed." }} />);
  const table = within(screen.getByRole("table", { name: "Network measurements" }));
  const before = within(table.getByRole("row", { name: /Before the choice/ }));
  expect(before.getAllByRole("cell").map(cell => cell.textContent)).toEqual(["0", "0", "0", "Completed", "–"]);
  const reject = within(table.getByRole("row", { name: /After No/ }));
  expect(reject.getAllByRole("cell").slice(0, 3).map(cell => cell.textContent)).toEqual(["–", "–", "–"]);
  expect(reject.getByText("Not measured")).toBeVisible();
  const accept = within(table.getByRole("row", { name: /After Yes/ }));
  expect(accept.getByText("Direct button")).toBeVisible();
  expect(accept.getByText("The scanner could not collect network observations after this choice.")).not.toBeVisible();
  expect(screen.queryByText(/stale.example/)).not.toBeInTheDocument();
  fireEvent.click(accept.getByText("Show diagnostic information"));
  expect(accept.getByText("The scanner could not collect network observations after this choice.")).toBeVisible();
  expect(accept.getByText("The observation window failed.")).toBeVisible();
  fireEvent.click(before.getByRole("button", { name: "Show 0 requests before the choice" }));
  expect(screen.getByText("No network requests were observed.")).toBeVisible();
  expect(reject.queryByRole("button")).not.toBeInTheDocument();
  expect(accept.queryByRole("button")).not.toBeInTheDocument();
});

test("does not invent zeros when a completed result lacks network data", () => {
  render(<NetworkMeasurements before={null} reject={{ status: "Completed" }}
    accept={{ status: "Completed", networkRequests: [] }} />);
  expect(screen.getAllByText("Network observations for this measurement are unavailable.")).toHaveLength(2);
  expect(screen.getAllByText("Not measured")).toHaveLength(2);
  expect(screen.getAllByText("Completed")).toHaveLength(1);
  expect(screen.getByRole("button", { name: "Show 0 requests after Yes" })).toBeVisible();
});

test("counts repeated calls while grouping domains case-insensitively", () => {
  render(<NetworkMeasurements before={[
    { id: "1", domain: "example.com", occurrenceCount: 2 },
    { id: "2", domain: "EXAMPLE.COM", occurrenceCount: 3 },
    { id: "3", domain: "cdn.example.com", partyType: "ThirdParty", occurrenceCount: 2 },
  ]} />);
  const row = within(screen.getByRole("row", { name: /Before the choice/ }));
  expect(row.getAllByRole("cell").slice(0, 3).map(cell => cell.textContent)).toEqual(["7", "2", "1"]);
  expect(screen.queryByText("example.com · 5 requests")).not.toBeInTheDocument();
  fireEvent.click(row.getByRole("button", { name: "Show 7 requests before the choice" }));
  expect(screen.getByText("example.com · 5 requests")).toBeVisible();
});

test("switches the shared domain list between measurements and closes it on a second click", () => {
  const request = (id, scenario, occurrenceCount) => ({
    id, domain: "shared.example", requestUrl: "https://shared.example/" + id,
    resourceType: "script", consentState: scenario, partyType: "ThirdParty", occurrenceCount,
  });
  const before = request("before", "BeforeConsent", 2);
  const rejected = request("rejected", "Rejected", 3);
  const accepted = request("accepted", "Accepted", 4);
  render(<NetworkMeasurements before={[before]}
    reject={{ status: "Completed", networkRequests: [rejected] }}
    accept={{ status: "Completed", networkRequests: [accepted] }} />);
  const firstButton = screen.getByRole("button", { name: "Show 2 requests before the choice" });
  const noButton = screen.getByRole("button", { name: "Show 3 requests after No" });
  const yesButton = screen.getByRole("button", { name: "Show 4 requests after Yes" });
  expect(screen.queryByRole("region", { name: "Requests for selected measurement" })).not.toBeInTheDocument();
  expect(firstButton).toHaveAttribute("aria-expanded", "false");
  fireEvent.click(firstButton);
  expect(firstButton).toHaveAttribute("aria-expanded", "true");
  const firstDomain = screen.getByText("shared.example · 2 requests");
  expect(firstDomain).toBeVisible();
  fireEvent.click(firstDomain);
  fireEvent.click(screen.getByText("View individual requests (2)"));
  expect(screen.getByText("/before", { selector: "summary code" })).toBeVisible();
  fireEvent.click(noButton);
  expect(firstButton).toHaveAttribute("aria-expanded", "false");
  expect(noButton).toHaveAttribute("aria-expanded", "true");
  expect(screen.queryByDisplayValue(before.requestUrl)).not.toBeInTheDocument();
  expect(screen.getByText("shared.example · 3 requests")).toBeVisible();
  expect(screen.getByText("/rejected", { selector: "summary code" })).not.toBeVisible();
  fireEvent.click(yesButton);
  expect(screen.queryByDisplayValue(rejected.requestUrl)).not.toBeInTheDocument();
  expect(screen.getByText("shared.example · 4 requests")).toBeVisible();
  expect(screen.getByDisplayValue(accepted.requestUrl)).not.toBeVisible();
  expect(screen.getAllByRole("region", { name: "Requests for selected measurement" })).toHaveLength(1);
  fireEvent.click(yesButton);
  expect(yesButton).toHaveAttribute("aria-expanded", "false");
  expect(screen.queryByRole("region", { name: "Requests for selected measurement" })).not.toBeInTheDocument();
  expect(screen.queryByDisplayValue(accepted.requestUrl)).not.toBeInTheDocument();
});
