import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import { changeReportLanguage } from "../i18n";
import TrackingComparisons from "./TrackingComparisons";
import { cookiesOnlyInMeasurement } from "./cookiesOnlyInMeasurement";

const cookie = (name, id = name, path = "/", domain = "example.com") => ({ id, name, path, domain });
function measurements() {
  const base = cookie("base");
  const choiceNo = cookie("choice", "choice-no", "/", ".EXAMPLE.com");
  const choiceYes = cookie("choice", "choice-yes");
  const no = cookie("only-no");
  const yes = cookie("only-yes");
  const noPath = cookie("same-name", "no-path", "/no");
  const yesPath = cookie("same-name", "yes-path", "/yes");
  return {
    before: [base],
    reject: { status: "Completed", cookies: [base, choiceNo, no, noPath],
      comparison: { addedCookies: [choiceNo, no, noPath], removedCookies: [], remainingCookies: [base] } },
    accept: { status: "Completed", cookies: [base, choiceYes, yes, yesPath],
      comparison: { addedCookies: [choiceYes, yes, yesPath], removedCookies: [], remainingCookies: [base] } },
  };
}

test.each(["sv", "en"])("opens truly exclusive No and Yes cookies inline in %s", async language => {
  await changeReportLanguage(language);
  const { before, reject, accept } = measurements();
  render(<TrackingComparisons kind="cookies" beforeCookies={before} reject={reject} accept={accept} />);
  fireEvent.click(screen.getByText(language === "sv" ? "Visa cookiejämförelse" : "Show cookie comparison"));
  const table = screen.getByRole("table");
  const rows = [...table.tBodies[0].rows];
  expect(screen.getByRole("columnheader", { name: language === "sv" ? "Nya sedan före valet" : "New since before the choice" })).toBeVisible();
  expect(screen.getByRole("columnheader", { name: language === "sv" ? "Endast i denna mätning" : "Only in this measurement" })).toBeVisible();
  for (const row of rows) {
    expect([...row.cells].slice(1).map(cell => cell.textContent.replace(/[▸▾]/g, ""))).toEqual(["3", "0", "1", "2"]);
    expect(within(row.cells[2]).queryByRole("button")).not.toBeInTheDocument();
  }
  const noButton = within(rows[0].cells[4]).getByRole("button");
  fireEvent.click(noButton);
  expect(rows[0].nextElementSibling.querySelector("td")).toHaveAttribute("colspan", "5");
  const noDetails = within(rows[0].nextElementSibling);
  expect(noDetails.getByText("only-no")).toBeVisible();
  expect(noDetails.queryByText("choice")).not.toBeInTheDocument();
  expect(noDetails.queryByText("only-yes")).not.toBeInTheDocument();
  const cookieSummary = noDetails.getByText("same-name").closest("summary");
  fireEvent.click(cookieSummary);
  fireEvent.click(within(cookieSummary.parentElement).getByText(language === "sv" ? "Visa tekniska detaljer" : "Show technical details"));
  expect(noDetails.getByText("/no")).toBeVisible();
  const yesButton = within(rows[1].cells[4]).getByRole("button");
  fireEvent.click(yesButton);
  expect(rows[0].nextElementSibling).toBe(rows[1]);
  expect(within(rows[1].nextElementSibling).getByText("only-yes")).toBeVisible();
  expect(table.querySelectorAll(".tracking-cookie-expanded-row")).toHaveLength(1);
  expect(noButton).toHaveAttribute("aria-expanded", "false");
  await act(() => changeReportLanguage(language === "sv" ? "en" : "sv"));
  expect(yesButton).toHaveAttribute("aria-expanded", "true");
  fireEvent.click(yesButton);
  expect(table.querySelector(".tracking-cookie-expanded-row")).toBeNull();
});

test("shows zero as plain text when all measurements contain the same cookie identity", () => {
  const shared = cookie("choice");
  const result = { status: "Completed", cookies: [shared],
    comparison: { addedCookies: [shared], removedCookies: [], remainingCookies: [] } };
  render(<TrackingComparisons kind="cookies" beforeCookies={[]} reject={result} accept={{ ...result }} />);
  fireEvent.click(screen.getByText("Show cookie comparison"));
  for (const row of screen.getByRole("table").tBodies[0].rows) {
    expect(row.cells[4]).toHaveTextContent(/^0$/);
    expect(within(row.cells[4]).queryByRole("button")).not.toBeInTheDocument();
  }
});

test.each(["before", "reject", "acceptCookies", "comparison"])("shows missing evidence rather than zero (%s)", missing => {
  const data = measurements();
  if (missing === "before") data.before = null;
  if (missing === "reject") data.reject.status = "ObservationFailed";
  if (missing === "acceptCookies") data.accept.cookies = null;
  if (missing === "comparison") data.accept.comparison = null;
  render(<TrackingComparisons kind="cookies" beforeCookies={data.before} reject={data.reject} accept={data.accept} />);
  fireEvent.click(screen.getByText("Show cookie comparison"));
  const missingNote = screen.getByText(/requires cookie evidence from all three measurements/);
  expect(missingNote).toBeVisible();
  for (const row of screen.getByRole("table").tBodies[0].rows) {
    expect(row.cells[4]).toHaveTextContent("–");
    const dash = row.cells[4].querySelector("span");
    expect(dash).toHaveAttribute("aria-describedby", missingNote.id);
    expect(dash).toHaveAttribute("title", missingNote.textContent);
    expect(within(row.cells[4]).queryByRole("button")).not.toBeInTheDocument();
  }
});


test.each(["sv", "en"])("replaces a fully unchanged comparison with a short explanation in %s", async language => {
  await changeReportLanguage(language);
  const shared = cookie("choice");
  const result = {
    status: "Completed", cookies: [shared],
    comparison: { addedCookies: [], removedCookies: [], remainingCookies: [shared] },
  };
  render(<TrackingComparisons kind="cookies" beforeCookies={[shared]}
    reject={result} accept={{ ...result, cookies: [{ ...shared, id: "another-id", domain: ".EXAMPLE.COM" }] }} />);
  expect(screen.getByText(language === "sv"
    ? "Samma cookies observerades i alla tre mätningarna. Jämförelsen utgår från namn, domän och sökväg."
    : "The same cookies were observed in all three measurements. Cookies are compared by name, domain and path.")).toBeVisible();
  expect(screen.queryByRole("table")).not.toBeInTheDocument();
  expect(screen.queryByText(language === "sv" ? "Visa cookiejämförelse" : "Show cookie comparison")).not.toBeInTheDocument();
  expect(screen.getByRole("button", { name: language === "sv" ? "Om cookiejämförelsen" : "About the cookie comparison" })).toBeVisible();
});

test.each(["name", "path", "domain"])("retains comparison evidence when equal counts have different cookie %s", changed => {
  const before = cookie("before");
  const after = { ...before, [changed]: changed === "path" ? "/new" : "other", id: "after" };
  const result = {
    status: "Completed", cookies: [after],
    comparison: { addedCookies: [after], removedCookies: [before], remainingCookies: [] },
  };
  render(<TrackingComparisons kind="cookies" beforeCookies={[before]} reject={result} accept={result} />);
  const disclosure = screen.getByText("Show cookie comparison").closest("details");
  expect(disclosure).not.toHaveAttribute("open");
  expect(screen.getByRole("table")).not.toBeVisible();
  fireEvent.click(screen.getByText("Show cookie comparison"));
  expect(disclosure).toHaveAttribute("open");
  expect(screen.getByRole("table")).toBeVisible();
  const firstRow = screen.getByRole("table").tBodies[0].rows[0];
  expect([...firstRow.cells].slice(1).map(cell => cell.textContent.replace(/[▸▾]/g, ""))).toEqual(["1", "1", "0", "0"]);
  fireEvent.click(within(firstRow.cells[1]).getByRole("button"));
  expect(firstRow.nextElementSibling).toHaveClass("tracking-cookie-expanded-row");
  fireEvent.click(screen.getByText("Show cookie comparison"));
  expect(disclosure).not.toHaveAttribute("open");
  expect(firstRow.nextElementSibling).not.toBeVisible();
});

test.each(["incomplete", "missingComparison", "missingIdentity"])("does not claim unchanged cookies when evidence is %s", missing => {
  const shared = cookie("choice");
  const result = {
    status: "Completed", cookies: [shared],
    comparison: { addedCookies: [], removedCookies: [], remainingCookies: [shared] },
  };
  const accept = { ...result };
  if (missing === "incomplete") accept.status = "ObservationFailed";
  if (missing === "missingComparison") accept.comparison = { addedCookies: [], removedCookies: [] };
  if (missing === "missingIdentity") accept.cookies = [{ name: "choice" }];
  render(<TrackingComparisons kind="cookies" beforeCookies={[shared]} reject={result} accept={accept} />);
  expect(screen.queryByText(/The same cookies were observed/)).not.toBeInTheDocument();
  fireEvent.click(screen.getByText("Show cookie comparison"));
  expect(screen.getByRole("table")).toBeVisible();
  if (missing !== "missingComparison") {
    expect(screen.getByText(/requires cookie evidence from all three measurements/)).toBeVisible();
  }
});

test("deduplicates identities while preserving cookie name and path case", () => {
  const no = [cookie("A", "1"), cookie("A", "2", "/", ".EXAMPLE.com"), cookie("a", "3"), cookie("A", "4", "/Other")];
  const reject = { status: "Completed", cookies: no, comparison: {} };
  const accept = { status: "Completed", cookies: [cookie("A", "new-id")], comparison: {} };
  expect(cookiesOnlyInMeasurement([], reject, accept, "Rejected").map(item => item.id)).toEqual(["3", "4"]);
});
