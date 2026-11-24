import { fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import CookieMeasurements from "./CookieMeasurements";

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
  const rejected = within(table.getByRole("row", { name: /After the visitor said no/ }));
  expect(table.getAllByRole("columnheader").map(cell => cell.textContent)).toEqual(["Measurement", "Cookies", "Summary"]);
  expect(rejected.getAllByRole("cell")[0]).toHaveTextContent(/^2$/);
  expect(table.queryByText(/new cookies compared with/)).not.toBeInTheDocument();
  expect(rejected.getByText("likely save the visitor’s choice")).toBeVisible();
  expect(rejected.getAllByRole("cell")[0].querySelector("button")).toBeNull();
  const accepted = within(table.getByRole("row", { name: /After the visitor said yes/ }));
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
  const before = within(table.getByRole("row", { name: /Before the visitor chose/ }));
  expect(before.getAllByRole("cell").map(cell => cell.textContent)).toEqual(["0", "No cookies observed"]);
  const rejected = within(table.getByRole("row", { name: /After the visitor said no/ }));
  expect(rejected.getAllByRole("cell")[0]).toHaveTextContent("–");
  expect(rejected.queryByRole("button")).not.toBeInTheDocument();
  expect(table.getAllByText("Not measured")).toHaveLength(2);
  expect(screen.queryByText("stale-cookie")).not.toBeInTheDocument();
  expect(before.queryByRole("button")).not.toBeInTheDocument();
  expect(screen.queryByRole("region", { name: "Cookies for selected measurement" })).not.toBeInTheDocument();
});

test("does not invent a new-cookie count when the comparison is unavailable", () => {
  const cookie = { id: "session", name: "session", domain: "example.com" };
  render(<CookieMeasurements cookies={{ before: [], reject: [], accept: [cookie] }}
    reject={{ status: "Completed", comparison: { addedCookies: [] } }}
    accept={{ status: "Completed", comparison: null }} />);
  const table = within(screen.getByRole("table", { name: "Cookie counts by visitor choice" }));
  expect(within(table.getByRole("row", { name: /After the visitor said no/ })).getAllByRole("cell")[0]).toHaveTextContent(/^0$/);
  expect(within(table.getByRole("row", { name: /After the visitor said yes/ })).getAllByRole("cell")[0]).toHaveTextContent(/^1$/);
  expect(table.queryByText(/new cookie compared with/)).not.toBeInTheDocument();
});

test("shows the actual added-cookie count when cookies both appear and disappear", () => {
  const cookie = (id, state) => ({ id, name: id, domain: "example.com", consentState: state });
  const before = [cookie("retained", "BeforeConsent"), cookie("removed", "BeforeConsent")];
  const retained = cookie("retained-after", "Rejected");
  const added = cookie("new-cookie", "Rejected");
  render(<CookieMeasurements cookies={{ before, reject: [retained, added] }}
    reject={{ status: "Completed", comparison: { addedCookies: [added], removedCookies: [before[1]] } }} />);
  const row = within(screen.getByRole("row", { name: /After the visitor said no/ }));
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
  let row = within(screen.getByRole("row", { name: /After the visitor said no/ }));
  expect(row.getAllByRole("cell")[0]).toHaveTextContent(/^1$/);
  expect(row.queryByText(/new cookie compared with/)).not.toBeInTheDocument();
  rerender(<CookieMeasurements cookies={{ before: null, reject: [before[0]] }}
    reject={{ status: "Completed", comparison: { addedCookies: [before[0]] } }} />);
  row = within(screen.getByRole("row", { name: /After the visitor said no/ }));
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
  const row = within(screen.getByRole("row", { name: /After the visitor said no/ }));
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
  expect(list.getByText("After the visitor said no", { selector: ".tracking-cookie-context" })).toBeVisible();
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
