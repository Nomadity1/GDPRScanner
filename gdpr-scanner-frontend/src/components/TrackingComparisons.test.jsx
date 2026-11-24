import { fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import TrackingComparisons from "./TrackingComparisons";
import { changeReportLanguage } from "../i18n";

test("uses clickable identity counts to reveal exactly one network evidence group", () => {
  const added = { id: "added", domain: "metrics.example", requestUrl: "https://metrics.example/collect?a=1",
    resourceType: "fetch", partyType: "ThirdParty", consentState: "Rejected", occurrenceCount: 3 };
  const removed = { ...added, id: "removed", requestUrl: "https://metrics.example/old", consentState: "BeforeConsent" };
  const cookie = { id: "cookie", name: "cookie-not-for-network", domain: "example.com" };
  render(<TrackingComparisons kind="requests" reject={{ status: "Completed", comparison: {
    addedRequests: [added], removedRequests: [removed], remainingRequests: [], addedCookies: [cookie],
  } }} accept={{ status: "ObservationFailed", comparison: { addedRequests: [added] } }} />);
  const table = within(screen.getByRole("table", { name: "Technical comparison" }));
  const rejected = within(table.getByRole("row", { name: /After No compared/ }));
  const buttons = rejected.getAllByRole("button");
  expect(buttons.map(button => button.textContent)).toEqual(["1", "1", "0"]);
  expect(screen.queryByDisplayValue(added.requestUrl)).not.toBeInTheDocument();
  fireEvent.click(buttons[0]);
  expect(buttons[0]).toHaveAttribute("aria-expanded", "true");
  const requestSummary = screen.getByText("metrics.example/collect").closest("summary");
  expect(requestSummary).toBeVisible();
  expect(requestSummary).toHaveTextContent("3 occurrences");
  expect(screen.queryByDisplayValue(removed.requestUrl)).not.toBeInTheDocument();
  fireEvent.click(requestSummary);
  fireEvent.click(within(requestSummary.parentElement).getByText("Full URL"));
  expect(screen.getByDisplayValue(added.requestUrl)).toBeVisible();
  fireEvent.click(buttons[1]);
  expect(buttons[0]).toHaveAttribute("aria-expanded", "false");
  expect(screen.getByText("metrics.example/old")).toBeVisible();
  expect(screen.queryByDisplayValue(added.requestUrl)).not.toBeInTheDocument();
  fireEvent.click(buttons[2]);
  expect(screen.getByText("No observations in this group.")).toBeVisible();
  fireEvent.click(buttons[2]);
  expect(screen.queryByText("No observations in this group.")).not.toBeInTheDocument();
  const accepted = within(table.getByRole("row", { name: /After Yes compared/ }));
  expect(accepted.queryByRole("button")).not.toBeInTheDocument();
  expect(accepted.getAllByRole("cell").map(cell => cell.textContent)).toEqual(["–", "–", "–"]);
  expect(screen.queryByText(cookie.name)).not.toBeInTheDocument();
});

test("retains cookies in their own comparison and distinguishes missing groups from known empty groups", () => {
  const cookie = { id: "cookie", name: "consent-choice", domain: "example.com", consentState: "Rejected" };
  render(<TrackingComparisons kind="cookies" reject={{ status: "Completed", comparison: {
    addedCookies: [cookie], remainingCookies: [], addedRequests: [{ id: "network", requestUrl: "https://network.example/path" }],
  } }} accept={{ status: "ControlMissing" }} />);
  const cookieTable = screen.getByRole("table", { name: "Cookie comparison" });
  expect(cookieTable).toBeVisible();
  const table = within(cookieTable);
  expect(table.getAllByRole("columnheader").map(cell => cell.textContent)).toEqual(["Comparison", "New", "Only before", "Observed in both"]);
  const rejected = within(table.getByRole("row", { name: /After No compared/ }));
  expect(rejected.getAllByRole("cell").map(cell => cell.textContent)).toEqual(["1", "–", "0"]);
  expect(screen.queryByText(cookie.name)).not.toBeInTheDocument();
  fireEvent.click(rejected.getByRole("button", { name: /Show New/ }));
  expect(screen.getByText(cookie.name)).toBeVisible();
  expect(screen.getByRole("heading", { name: "New cookies — After No compared with before the choice (1)" })).toBeVisible();
  expect(screen.queryByText(/network.example/)).not.toBeInTheDocument();
});

test("ignores comparison payloads from incomplete scenarios", () => {
  const { container } = render(<TrackingComparisons kind="requests"
    reject={{ status: "InteractionFailed", comparison: { addedRequests: [] } }}
    accept={{ status: "NotAttempted" }} />);
  expect(container).toBeEmptyDOMElement();
});

test("distinguishes known empty network groups from missing comparison fields", () => {
  render(<TrackingComparisons kind="requests" reject={{ status: "Completed", comparison: { addedRequests: [] } }}
    accept={{ status: "Completed" }} />);
  const table = within(screen.getByRole("table", { name: "Technical comparison" }));
  const rejected = within(table.getByRole("row", { name: /After No compared/ }));
  expect(rejected.getAllByRole("cell").map(cell => cell.textContent)).toEqual(["0", "–", "–"]);
  const accepted = within(table.getByRole("row", { name: /After Yes compared/ }));
  expect(accepted.getAllByRole("cell").map(cell => cell.textContent)).toEqual(["–", "–", "–"]);
});

test.each(["en", "sv"])("shows the cookie comparison explanation only through its info button in %s", async language => {
  await changeReportLanguage(language);
  render(<TrackingComparisons kind="cookies"
    reject={{ status: "Completed", comparison: { addedCookies: [], removedCookies: [], remainingCookies: [] } }} />);
  const title = language === "sv" ? "Cookie-jämförelse" : "Cookie comparison";
  const infoTitle = language === "sv" ? "Om cookie-jämförelsen" : "About the cookie comparison";
  const explanation = language === "sv"
    ? "Jämförelsen visar observationer. Den visar inte i sig om cookies skapades eller raderades."
    : "The comparison describes observations. It does not by itself establish whether cookies were created or deleted.";
  const button = screen.getByRole("button", { name: infoTitle });
  expect(within(button.closest("header")).getByRole("heading", { name: title })).toBeVisible();
  expect(screen.getByRole("columnheader", { name: language === "sv" ? "Endast före" : "Only before" })).toBeVisible();
  expect(screen.getByText(explanation)).not.toBeVisible();
  const dialog = screen.getByRole("dialog", { hidden: true });
  // jsdom lacks the native dialog methods used by browsers.
  dialog.showModal = () => dialog.setAttribute("open", "");
  dialog.close = () => {
    dialog.removeAttribute("open");
    fireEvent(dialog, new Event("close"));
  };
  fireEvent.click(button);
  expect(screen.getByRole("dialog", { name: infoTitle })).toBeVisible();
  expect(screen.getByText(explanation)).toBeVisible();
  expect(within(dialog).getByText(language === "sv"
    ? "Observerades före valet men inte i den senare mätningen."
    : "Observed before the choice but not in the later measurement.")).toBeVisible();
  fireEvent.click(within(dialog).getByRole("button", { name: language === "sv" ? "Stäng" : "Close" }));
  expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  expect(button).toHaveFocus();
});
