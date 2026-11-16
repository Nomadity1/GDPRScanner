import { fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import RejectResult from "./RejectResult";

const emptyComparison = { addedCookies: [], removedCookies: [], remainingCookies: [], addedRequests: [], removedRequests: [], remainingRequests: [] };

test("shows missing data without inventing a successful empty measurement", () => {
  render(<RejectResult reject={null} />);
  expect(screen.getByText("Reject result is not available for this scan.")).toBeInTheDocument();
  expect(screen.queryByRole("region", { name: "Reject comparison" })).not.toBeInTheDocument();
});

test.each([
  ["NotAttempted", "The Reject scenario was not attempted."],
  ["ControlMissing", "No usable direct Reject control was identified. Rejecting through cookie settings may require additional steps."],
  ["InteractionFailed", "The Reject control could not be interacted with."],
  ["ObservationFailed", "The observations after Reject could not be collected."],
  ["Unexpected", "The Reject result has an unrecognized status."],
])("does not display comparisons for %s", (status, message) => {
  // Even unexpected comparison data must not override an incomplete outcome.
  render(<RejectResult reject={{ status, comparison: emptyComparison }} />);
  expect(screen.getByText(message)).toBeInTheDocument();
  expect(screen.queryByRole("region", { name: "Reject comparison" })).not.toBeInTheDocument();
  expect(screen.queryByText("Cookies after Reject")).not.toBeInTheDocument();
});

test("shows completed measurements and evidence in all six comparison groups", () => {
  const cookie = (name, state = "Rejected") => ({ id: name, name, domain: "example.com", path: "/", consentState: state });
  const request = (name, state = "Rejected") => ({ id: name, requestUrl: `https://example.com/${name}`, resourceType: "fetch", consentState: state });
  render(<RejectResult reject={{
    status: "Completed", cookies: [cookie("added-cookie"), cookie("shared-cookie")], networkRequests: [request("added-request")],
    comparison: {
      addedCookies: [cookie("added-cookie")], removedCookies: [cookie("removed-cookie", "BeforeConsent")], remainingCookies: [cookie("shared-cookie")],
      addedRequests: [request("added-request")], removedRequests: [request("removed-request", "BeforeConsent")], remainingRequests: [request("shared-request")],
    },
  }} />);
  expect(screen.getByText("Measurement completed")).toBeInTheDocument();
  expect(screen.getByText("Cookies after Reject").nextElementSibling).toHaveTextContent("2");
  expect(screen.getByText("Requests during Reject").nextElementSibling).toHaveTextContent("1");
  const comparison = screen.getByRole("region", { name: "Reject comparison" });
  const details = comparison.querySelectorAll(":scope > details");
  expect(details).toHaveLength(6);
  for (const group of details) {
    fireEvent.click(group.querySelector("summary"));
    expect(group.querySelector("summary")).toHaveTextContent("(1)");
    expect(within(group).getAllByRole("listitem")).toHaveLength(1);
  }
  expect(screen.getByText("removed-cookie")).toBeVisible();
  expect(screen.getByDisplayValue("https://example.com/removed-request")).not.toBeVisible();
  const removedRequest = screen.getByText("example.com/removed-request").closest("summary");
  fireEvent.click(removedRequest);
  expect(screen.getByDisplayValue("https://example.com/removed-request")).not.toBeVisible();
  fireEvent.click(within(removedRequest.parentElement).getByText("Full URL"));
  expect(screen.getByDisplayValue("https://example.com/removed-request")).toBeVisible();
  expect(screen.getByText(/not proof that it was blocked/)).toBeInTheDocument();
});

test("a completed empty measurement still shows a comparison", () => {
  render(<RejectResult reject={{ status: "Completed", cookies: [], networkRequests: [], comparison: emptyComparison }} />);
  expect(screen.getByRole("region", { name: "Reject comparison" })).toBeInTheDocument();
  expect(screen.getAllByText(/\(0\)$/)).toHaveLength(6);
});

test("a missing comparison is displayed as unavailable rather than zero differences", () => {
  render(<RejectResult reject={{ status: "Completed", cookies: [], networkRequests: [], comparison: null }} />);
  expect(screen.getByText("The comparison with Before consent is not available.")).toBeInTheDocument();
  expect(screen.queryByRole("region", { name: "Reject comparison" })).not.toBeInTheDocument();
});

test("shows the scenario's error explanation", () => {
  render(<RejectResult reject={{ status: "InteractionFailed", errorMessage: "The Reject control is disabled." }} />);
  expect(screen.getByRole("alert")).toHaveTextContent("The Reject control is disabled.");
});


test.each([
  ["DirectControl", "Direct Reject control"],
  ["SettingsFlow", "Cookie settings"],
])("shows how the rejection was performed: %s", (rejectionMethod, label) => {
  render(<RejectResult reject={{ status: "Completed", rejectionMethod, comparison: emptyComparison }} />);
  expect(screen.getByText(`Rejection method: ${label}`)).toBeInTheDocument();
  if (rejectionMethod === "SettingsFlow") {
    expect(screen.getByText(/Optional categories were verified as disabled/)).toBeInTheDocument();
  }
});

test("explains unsupported settings without displaying a comparison", () => {
  render(<RejectResult reject={{ status: "SettingsUnsupported", rejectionMethod: "None",
    errorMessage: "The Cookiebot categories are incomplete. No selection was saved.", comparison: emptyComparison }} />);
  expect(screen.getByText("Settings flow unsupported")).toBeInTheDocument();
  expect(screen.getByText("The Cookiebot categories are incomplete. No selection was saved.")).toBeInTheDocument();
  expect(screen.queryByRole("region", { name: "Reject comparison" })).not.toBeInTheDocument();
});

test("preserves the rejection method when measurement fails", () => {
  render(<RejectResult reject={{ status: "ObservationFailed", rejectionMethod: "SettingsFlow" }} />);
  expect(screen.getByText("Rejection method: Cookie settings")).toBeInTheDocument();
  expect(screen.getByRole("alert")).toBeInTheDocument();
  expect(screen.queryByRole("region", { name: "Reject comparison" })).not.toBeInTheDocument();
});
