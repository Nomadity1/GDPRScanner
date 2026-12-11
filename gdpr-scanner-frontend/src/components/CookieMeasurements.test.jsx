import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import CookieMeasurements from "./CookieMeasurements";
import { changeReportLanguage } from "../i18n";

test("places counts and assessments in rows and navigates one cookie list at a time", () => {
  const choices = ["consent-a", "consent-b"].map(id => ({
    id, name: id, domain: "example.com", consentState: "Rejected",
    assessment: { kind: "savesChoice", purpose: "consentManagement", label: "Likely consent preference" },
  }));
  const analytics = { id: "analytics", name: "_ga", domain: "example.com", consentState: "Accepted",
    assessment: { kind: "observed", purpose: "analytics", label: "Likely analytics" } };
  render(<CookieMeasurements cookies={{ before: [], reject: choices, accept: [...choices, analytics] }}
    reject={{ status: "Completed", comparison: { addedCookies: choices } }}
    accept={{ status: "Completed", comparison: { addedCookies: [...choices, analytics] } }} />);
  const table = within(screen.getByRole("table", { name: "Cookie counts by visitor choice" }));
  const rejected = within(table.getByRole("row", { name: /After No/ }));
  expect(table.getAllByRole("columnheader").map(cell => cell.textContent)).toEqual(["Measurement", "Cookies", "Summary"]);
  expect(rejected.getAllByRole("cell")[0]).toHaveTextContent(/^2$/);
  expect(table.queryByText(/new cookies compared with/)).not.toBeInTheDocument();
  expect(rejected.getByText("likely save the visitor’s choice")).toBeVisible();
  expect(rejected.getAllByRole("cell")[0].querySelector("button")).toBeNull();
  const accepted = within(table.getByRole("row", { name: /After Yes/ }));
  expect(accepted.getByText("likely save the visitor’s choice")).toBeVisible();
  expect(accepted.getByText("is likely analytics/marketing")).toBeVisible();
  expect(accepted.queryByText(/Review these cookies/)).not.toBeInTheDocument();
  expect(screen.queryByRole("region", { name: "Cookies for selected measurement" })).not.toBeInTheDocument();
  fireEvent.click(rejected.getByText("likely save the visitor’s choice"));
  expect(screen.getByText("consent-a")).toBeVisible();
  expect(screen.queryByText("_ga")).not.toBeInTheDocument();
  const analyticsButton = accepted.getByRole("button", { name: /Show Cookies likely used for analytics/ });
  fireEvent.click(accepted.getByText("is likely analytics/marketing"));
  expect(screen.getByText("_ga")).toBeVisible();
  expect(screen.queryByText("consent-a")).not.toBeInTheDocument();
  expect(rejected.getByRole("button")).toHaveAttribute("aria-expanded", "false");
  fireEvent.click(analyticsButton);
  expect(screen.queryByText("_ga")).not.toBeInTheDocument();
  expect(screen.queryByRole("region", { name: "Cookies for selected measurement" })).not.toBeInTheDocument();
});

test("distinguishes measured zero from missing cookies and unavailable comparisons", () => {
  render(<CookieMeasurements cookies={{ before: [], reject: null, accept: [{ id: "stale", name: "stale-cookie" }] }}
    reject={{ status: "Completed", comparison: { addedCookies: [] } }}
    accept={{ status: "ObservationFailed", comparison: { addedCookies: [] } }} />);
  const table = within(screen.getByRole("table", { name: "Cookie counts by visitor choice" }));
  const before = within(table.getByRole("row", { name: /Before the choice/ }));
  expect(before.getAllByRole("cell").map(cell => cell.textContent)).toEqual(["0", "No cookies observed"]);
  const rejected = within(table.getByRole("row", { name: /After No/ }));
  expect(rejected.getAllByRole("cell")[0]).toHaveTextContent("–");
  expect(rejected.queryByRole("button")).not.toBeInTheDocument();
  expect(table.getAllByText("Not measured")).toHaveLength(2);
  expect(screen.queryByText("stale-cookie")).not.toBeInTheDocument();
  expect(before.queryByRole("button")).not.toBeInTheDocument();
  expect(screen.queryByRole("region", { name: "Cookies for selected measurement" })).not.toBeInTheDocument();
});

test.each(["sv", "en"].flatMap(language =>
  ["NotAttempted", "ControlMissing", "SettingsUnsupported", "InteractionFailed", "ObservationFailed", undefined]
    .map(status => [language, status])))("keeps unavailable choices unmeasured in %s for status %s", async (language, status) => {
  await act(() => changeReportLanguage(language));
  // Even an empty or stale cookie array must not turn a failed measurement into zero or a count.
  render(<CookieMeasurements cookies={{ before: [], reject: [], accept: [{ id: "stale", name: "stale-cookie" }] }}
    reject={status ? { status } : undefined} accept={status ? { status } : undefined} />);
  const table = within(screen.getByRole("table", {
    name: language === "sv" ? "Antal cookies per besökarval" : "Cookie counts by visitor choice",
  }));
  const rows = table.getAllByRole("row");
  expect(within(rows[1]).getAllByRole("cell")[0]).toHaveTextContent(/^0$/);
  for (const row of rows.slice(2)) {
    const cells = within(row).getAllByRole("cell");
    expect(cells[0]).toHaveTextContent(/^–$/);
    expect(within(cells[1]).getByText(language === "sv" ? "Mätning saknas" : "Not measured")).toBeVisible();
    expect(within(row).queryByRole("button")).not.toBeInTheDocument();
  }
  expect(screen.queryByText("stale-cookie")).not.toBeInTheDocument();
});

test("does not invent a new-cookie count when the comparison is unavailable", () => {
  const cookie = { id: "session", name: "session", domain: "example.com" };
  render(<CookieMeasurements cookies={{ before: [], reject: [], accept: [cookie] }}
    reject={{ status: "Completed", comparison: { addedCookies: [] } }}
    accept={{ status: "Completed", comparison: null }} />);
  const table = within(screen.getByRole("table", { name: "Cookie counts by visitor choice" }));
  expect(within(table.getByRole("row", { name: /After No/ })).getAllByRole("cell")[0]).toHaveTextContent(/^0$/);
  expect(within(table.getByRole("row", { name: /After Yes/ })).getAllByRole("cell")[0]).toHaveTextContent(/^1$/);
  expect(table.queryByText(/new cookie compared with/)).not.toBeInTheDocument();
});

test("shows the actual added-cookie count when cookies both appear and disappear", () => {
  const cookie = (id, state) => ({ id, name: id, domain: "example.com", consentState: state });
  const before = [cookie("retained", "BeforeConsent"), cookie("removed", "BeforeConsent")];
  const retained = cookie("retained-after", "Rejected");
  const added = cookie("new-cookie", "Rejected");
  render(<CookieMeasurements cookies={{ before, reject: [retained, added] }}
    reject={{ status: "Completed", comparison: { addedCookies: [added], removedCookies: [before[1]] } }} />);
  const row = within(screen.getByRole("row", { name: /After No/ }));
  expect(row.getAllByRole("cell")[0]).toHaveTextContent(/^2$/);
  expect(row.getByText("1 new cookie compared with before the choice")).toBeVisible();
  fireEvent.click(row.getByRole("button"));
  const list = within(screen.getByRole("region", { name: "Cookies for selected measurement" }));
  expect(list.queryByText(/cookie was observed here/)).not.toBeInTheDocument();
  const newCookie = list.getByText("new-cookie");
  const oldCookie = list.getByText("retained-after");
  expect(newCookie.compareDocumentPosition(oldCookie) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  expect(list.queryByText("New since the measurement before the choice")).not.toBeInTheDocument();
});

test("omits the comparison note when there are no new cookies or the baseline is unavailable", () => {
  const before = [{ id: "one", name: "one" }, { id: "two", name: "two" }];
  const { rerender } = render(<CookieMeasurements cookies={{ before, reject: [before[0]] }}
    reject={{ status: "Completed", comparison: { addedCookies: [] } }} />);
  let row = within(screen.getByRole("row", { name: /After No/ }));
  expect(row.getAllByRole("cell")[0]).toHaveTextContent(/^1$/);
  expect(row.queryByText(/new cookie compared with/)).not.toBeInTheDocument();
  rerender(<CookieMeasurements cookies={{ before: null, reject: [before[0]] }}
    reject={{ status: "Completed", comparison: { addedCookies: [before[0]] } }} />);
  row = within(screen.getByRole("row", { name: /After No/ }));
  expect(row.getAllByRole("cell")[0]).toHaveTextContent(/^1$/);
  expect(row.queryByText(/new cookie compared with/)).not.toBeInTheDocument();
});

test("opens only the chosen category and counts new cookies within that category", () => {
  const makeCookie = (id, assessment) => ({ id, name: id, domain: "example.com", consentState: "Rejected", assessment });
  const choiceA = makeCookie("choice-new", { kind: "savesChoice", purpose: "consentManagement", label: "Likely consent preference" });
  const choiceB = makeCookie("choice-existing", { kind: "savesChoice", purpose: "consentManagement", label: "Likely consent preference" });
  const analytics = makeCookie("analytics-new", { purpose: "analytics", kind: "manualReview", label: "Possible analytics purpose" });
  const reviewA = makeCookie("review-new");
  const reviewB = makeCookie("review-existing", { kind: "manualReview", catalogHint: { category: "Functional" } });
  const reviewC = makeCookie("purpose-unconfirmed", { kind: "observed" });
  const rejectedCookies = [choiceB, reviewB, analytics, reviewA, choiceA, reviewC];
  render(<CookieMeasurements cookies={{ before: [choiceB, reviewB, reviewC], reject: rejectedCookies }}
    reject={{ status: "Completed", comparison: { addedCookies: [choiceA, analytics, reviewA] } }} />);
  const row = within(screen.getByRole("row", { name: /After No/ }));
  expect(row.getAllByRole("cell")[0]).toHaveTextContent(/^6$/);
  expect(row.getAllByRole("cell")[0].querySelector("button")).toBeNull();
  expect(row.getAllByRole("button").map(button => button.querySelector("strong")?.textContent)).toEqual(["2", "1", "3"]);
  expect(row.getByText("3 new cookies compared with before the choice")).toBeVisible();
  fireEvent.click(row.getByRole("button", { name: /Cookies likely to save/ }));
  let list = within(screen.getByRole("region", { name: "Cookies for selected measurement" }));
  expect(list.getByText("choice-new")).toBeVisible();
  expect(list.getByText("choice-existing")).toBeVisible();
  expect(list.queryByText("analytics-new")).not.toBeInTheDocument();
  expect(list.queryByText("review-new")).not.toBeInTheDocument();
  expect(list.queryByText(/cookie was observed here/)).not.toBeInTheDocument();
  const reviewButton = row.getByRole("button", { name: /Cookies that need review/ });
  fireEvent.click(reviewButton);
  list = within(screen.getByRole("region", { name: "Cookies for selected measurement" }));
  expect(list.getByRole("heading", { name: "Cookies that need review (3)" })).toBeVisible();
  expect(list.getByText("After No", { selector: ".tracking-cookie-context" })).toBeVisible();
  expect(list.getByText("review-new")).toBeVisible();
  expect(list.getByText("review-existing")).toBeVisible();
  expect(list.getByText("purpose-unconfirmed")).toBeVisible();
  expect(list.queryByText("choice-new")).not.toBeInTheDocument();
  expect(list.queryByText("analytics-new")).not.toBeInTheDocument();
  expect(list.queryByText(/cookie was observed here/)).not.toBeInTheDocument();
  expect(list.queryByText(/3 cookies were observed here/)).not.toBeInTheDocument();
  fireEvent.click(reviewButton);
  expect(screen.queryByRole("region", { name: "Cookies for selected measurement" })).not.toBeInTheDocument();
});

test.each(["en", "sv"])("expands the selected category directly below its measurement in %s", async language => {
  await act(() => changeReportLanguage(language));
  const choice = { id: "choice", name: "choice-cookie", domain: "example.com", consentState: "Rejected",
    assessment: { kind: "savesChoice", purpose: "consentManagement", label: "Likely consent preference", reasonCode: "consentPatternAfterChoice" } };
  const review = { id: "review", name: "review-cookie", domain: "example.com", consentState: "Rejected", path: "/account",
    assessment: { kind: "manualReview", purpose: "unknown", label: "Purpose unknown · Manual review", reasonCode: "unknown" } };
  const analytics = { id: "analytics", name: "_ga", domain: "example.com", consentState: "Accepted",
    assessment: { kind: "observed", purpose: "analytics", label: "Likely analytics", reasonCode: "analyticsObserved" } };
  render(<CookieMeasurements cookies={{ before: [], reject: [choice, review], accept: [analytics] }}
    reject={{ status: "Completed", comparison: { addedCookies: [choice, review] } }}
    accept={{ status: "Completed", comparison: { addedCookies: [analytics] } }} />);
  const tableElement = screen.getByRole("table");
  const measurementRows = within(tableElement).getAllByRole("rowheader").map(header => header.closest("tr"));
  const rejectedRow = measurementRows[1];
  const acceptedRow = measurementRows[2];
  const choiceButton = within(rejectedRow).getAllByRole("button")[0];
  const reviewButton = within(rejectedRow).getAllByRole("button")[1];
  const acceptedButton = within(acceptedRow).getByRole("button");

  expect(choiceButton).toHaveAttribute("aria-expanded", "false");
  expect(choiceButton.querySelector(".tracking-cookie-group-chevron")).toHaveTextContent("▸");
  choiceButton.focus();
  fireEvent.click(choiceButton);
  let expanded = rejectedRow.nextElementSibling;
  expect(expanded).toHaveClass("tracking-cookie-expanded-row");
  expect(expanded.nextElementSibling).toBe(acceptedRow);
  expect(expanded.querySelector("td")).toHaveAttribute("colspan", "3");
  expect(tableElement).toContainElement(expanded);
  expect(choiceButton).toHaveAttribute("aria-expanded", "true");
  expect(choiceButton.querySelector(".tracking-cookie-group-chevron")).toHaveTextContent("▾");
  expect(expanded.querySelector("section").id).toBe(choiceButton.getAttribute("aria-controls"));
  expect(choiceButton).toHaveFocus();
  const choiceSummary = within(expanded).getByText("choice-cookie").closest("summary");
  expect(choiceSummary.querySelector(".cookie-assessment-badge")).toBeNull();
  fireEvent.click(choiceSummary);
  expect(within(expanded).getByText(language === "sv" ? "Troligt syfte" : "Likely purpose")).toBeVisible();

  fireEvent.click(reviewButton);
  expanded = rejectedRow.nextElementSibling;
  expect(tableElement.querySelectorAll(".tracking-cookie-expanded-row")).toHaveLength(1);
  expect(screen.queryByText("choice-cookie")).not.toBeInTheDocument();
  expect(choiceButton).toHaveAttribute("aria-expanded", "false");
  const reviewSummary = within(expanded).getByText("review-cookie").closest("summary");
  expect(reviewSummary.querySelector(".cookie-assessment-badge")).not.toBeNull();
  fireEvent.click(reviewSummary);
  const technical = within(expanded).getByText(language === "sv" ? "Visa tekniska detaljer" : "Show technical details");
  expect(within(expanded).getByText("/account")).not.toBeVisible();
  fireEvent.click(technical);
  expect(within(expanded).getByText("/account")).toBeVisible();

  fireEvent.click(acceptedButton);
  expect(rejectedRow.nextElementSibling).toBe(acceptedRow);
  expect(acceptedRow.nextElementSibling).toHaveClass("tracking-cookie-expanded-row");
  expect(tableElement.querySelectorAll(".tracking-cookie-expanded-row")).toHaveLength(1);
  const analyticsSummary = within(acceptedRow.nextElementSibling).getByText("_ga").closest("summary");
  expect(analyticsSummary.querySelector(".cookie-assessment-badge")).toBeNull();
  fireEvent.click(acceptedButton);
  expect(tableElement.querySelector(".tracking-cookie-expanded-row")).toBeNull();
  expect(acceptedButton).toHaveAttribute("aria-expanded", "false");
});
