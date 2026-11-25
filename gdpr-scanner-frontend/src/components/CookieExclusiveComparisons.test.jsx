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
  for (const row of screen.getByRole("table").tBodies[0].rows) {
    expect(row.cells[4]).toHaveTextContent("–");
    expect(within(row.cells[4]).queryByRole("button")).not.toBeInTheDocument();
  }
});

test("deduplicates identities while preserving cookie name and path case", () => {
  const no = [cookie("A", "1"), cookie("A", "2", "/", ".EXAMPLE.com"), cookie("a", "3"), cookie("A", "4", "/Other")];
  const reject = { status: "Completed", cookies: no, comparison: {} };
  const accept = { status: "Completed", cookies: [cookie("A", "new-id")], comparison: {} };
  expect(cookiesOnlyInMeasurement([], reject, accept, "Rejected").map(item => item.id)).toEqual(["3", "4"]);
});
