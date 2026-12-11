import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import TrackingComparisons from "./TrackingComparisons";
import { changeReportLanguage } from "../i18n";

test.each(["en", "sv"])("expands network comparisons inside the selected table row in %s", async language => {
  await changeReportLanguage(language);
  const request = { id: "one", domain: "example.com", requestUrl: "https://example.com/one",
    resourceType: "fetch", consentState: "Rejected" };
  const comparison = { addedRequests: [request], removedRequests: [], remainingRequests: [request] };
  render(<TrackingComparisons kind="requests" reject={{ status: "Completed", comparison }}
    accept={{ status: "Completed", comparison }} />);
  const table = screen.getByRole("table");
  const [noRow, yesRow] = table.tBodies[0].rows;
  const [newButton, remainingButton] = within(noRow).getAllByRole("button");
  expect(within(noRow.cells[2]).queryByRole("button")).not.toBeInTheDocument();
  fireEvent.click(newButton);
  const details = document.getElementById(newButton.getAttribute("aria-controls"));
  expect(details.closest("tr")).toBe(noRow.nextElementSibling);
  expect(details.closest("td")).toHaveAttribute("colspan", "4");
  expect(table).toContainElement(details);
  expect(within(details).getByText("example.com/one").closest("summary")).toBeVisible();
  fireEvent.click(remainingButton);
  expect(newButton).toHaveAttribute("aria-expanded", "false");
  expect(remainingButton).toHaveAttribute("aria-expanded", "true");
  const yesButton = within(yesRow).getAllByRole("button")[0];
  fireEvent.click(yesButton);
  expect(table.querySelectorAll(".tracking-network-expanded-row")).toHaveLength(1);
  expect(document.getElementById(yesButton.getAttribute("aria-controls")).closest("tr"))
    .toBe(yesRow.nextElementSibling);
  fireEvent.click(yesButton);
  expect(table.querySelector(".tracking-network-expanded-row")).toBeNull();
});

test("uses clickable identity counts to reveal exactly one network evidence group", () => {
  const added = { id: "added", domain: "metrics.example", requestUrl: "https://metrics.example/collect?a=1",
    resourceType: "fetch", partyType: "ThirdParty", consentState: "Rejected", occurrenceCount: 3 };
  const removed = { ...added, id: "removed", requestUrl: "https://metrics.example/old", consentState: "BeforeConsent" };
  const cookie = { id: "cookie", name: "cookie-not-for-network", domain: "example.com" };
  render(<TrackingComparisons kind="requests" reject={{ status: "Completed", comparison: {
    addedRequests: [added], removedRequests: [removed], remainingRequests: [], addedCookies: [cookie],
  } }} accept={{ status: "ObservationFailed", comparison: { addedRequests: [added] } }} />);
  const table = within(screen.getByRole("table", { name: "Technical comparison" }));
  const rejected = within(table.getByRole("row", { name: /After No/ }));
  const buttons = rejected.getAllByRole("button");
  expect(buttons.map(button => button.firstElementChild.textContent)).toEqual(["1", "1"]);
  expect(rejected.getAllByRole("cell")[2]).toHaveTextContent("0");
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
  fireEvent.click(buttons[1]);
  expect(buttons[1]).toHaveAttribute("aria-expanded", "false");
  expect(screen.queryByText("metrics.example/old")).not.toBeInTheDocument();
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
  expect(screen.getByRole("table", { name: "Cookie comparison" })).not.toBeVisible();
  fireEvent.click(screen.getByText("Show cookie comparison"));
  const cookieTable = screen.getByRole("table", { name: "Cookie comparison" });
  expect(cookieTable).toBeVisible();
  const table = within(cookieTable);
  expect(table.getAllByRole("columnheader").map(cell => cell.textContent)).toEqual(["Comparison", "New since before the choice", "Only before", "Observed in both", "Only in this measurement"]);
  const rejected = within(table.getByRole("row", { name: /After No/ }));
  expect(rejected.getAllByRole("cell").map(cell => cell.textContent.replace(/[▸▾]/g, ""))).toEqual(["1", "–", "0", "–"]);
  expect(screen.queryByText(cookie.name)).not.toBeInTheDocument();
  fireEvent.click(rejected.getByRole("button", { name: /Show New/ }));
  expect(screen.getByText(cookie.name)).toBeVisible();
  expect(screen.getByRole("heading", { name: "New cookies — After No (1)" })).toBeVisible();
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
  const rejected = within(table.getByRole("row", { name: /After No/ }));
  expect(rejected.getAllByRole("cell").map(cell => cell.textContent.replace(/[▸▾]/g, ""))).toEqual(["0", "–", "–"]);
  const accepted = within(table.getByRole("row", { name: /After Yes compared/ }));
  expect(accepted.getAllByRole("cell").map(cell => cell.textContent)).toEqual(["–", "–", "–"]);
});

test.each(["en", "sv"])("shows the cookie comparison explanation only through its info button in %s", async language => {
  await changeReportLanguage(language);
  render(<TrackingComparisons kind="cookies"
    reject={{ status: "Completed", comparison: { addedCookies: [], removedCookies: [], remainingCookies: [] } }} />);
  const title = language === "sv" ? "Cookiejämförelse" : "Cookie comparison";
  const infoTitle = language === "sv" ? "Om cookiejämförelsen" : "About the cookie comparison";
  const explanation = language === "sv"
    ? "Jämförelsen visar observationer. Den visar inte i sig om cookies skapades eller raderades."
    : "The comparison describes observations. It does not by itself establish whether cookies were created or deleted.";
  const button = screen.getByRole("button", { name: infoTitle });
  expect(within(button.closest("header")).getByRole("heading", { name: title })).toBeVisible();
  fireEvent.click(screen.getByText(language === "sv" ? "Visa cookiejämförelse" : "Show cookie comparison"));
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
  expect(within(dialog).getByText(language === "sv" ? "Nya sedan före valet:" : "New since before the choice:")).toBeVisible();
  expect(within(dialog).getByText(language === "sv" ? "Endast i denna mätning:" : "Only in this measurement:")).toBeVisible();
  expect(within(dialog).getByText(language === "sv" ? /Alla tre mätningarna behöver/ : /All three measurements must/)).toBeVisible();
  expect(within(dialog).getByText(language === "sv" ? /Exempel:/ : /Example:/)).toHaveTextContent(language === "sv"
    ? "Exempel: I raden Efter JA räknas cookies som inte observerades före valet eller efter NEJ. En cookie som observerades efter både NEJ och JA räknas alltså inte här."
    : "Example: In the After Yes row, this counts cookies that were not observed before the choice or after No. A cookie observed after both No and Yes is therefore not counted here.");
  expect(within(dialog).getByRole("heading", { name: language === "sv" ? "Så jämförs cookies" : "How cookies are compared" })).toBeVisible();
  expect(within(dialog).getByText(language === "sv"
    ? "Cookies med samma namn, domän och sökväg räknas som samma cookie i alla jämförelser."
    : "Cookies with the same name, domain and path count as the same cookie in all comparisons.")).toBeVisible();
  const explanations = within(dialog).getAllByRole("listitem").map(item => item.textContent);
  expect(explanations).toContain(language === "sv"
    ? "0 = inga cookies observerades enbart här."
    : "0 = no cookies were observed only here.");
  expect(explanations).toContain(language === "sv"
    ? "– = underlaget räcker inte för att avgöra detta."
    : "– = there is not enough evidence to determine this.");
  expect(explanations).toContain(language === "sv"
    ? "Nya sedan före valet jämför bara med mätningen före valet."
    : "New since before the choice compares only with the measurement before the choice.");
  expect(explanations).toContain(language === "sv"
    ? "Endast i denna mätning jämför med båda de andra mätningarna."
    : "Only in this measurement compares with both of the other measurements.");
  expect(within(dialog).getByText(language === "sv"
    ? "Observerades före valet men inte i den senare mätningen."
    : "Observed before the choice but not in the later measurement.")).toBeVisible();
  fireEvent.click(within(dialog).getByRole("button", { name: language === "sv" ? "Stäng" : "Close" }));
  expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  expect(button).toHaveFocus();
});

test.each(["en", "sv"])("opens cookie comparison groups inline with non-interactive zeros in %s", async language => {
  await act(() => changeReportLanguage(language));
  const cookie = (id, state) => ({ id, name: id, domain: "example.com", consentState: state, path: "/" + id, expiresAtUtc: null });
  const added = cookie("new-cookie", "Rejected");
  const removed = cookie("before-cookie", "BeforeConsent");
  const remaining = cookie("both-cookie", "Rejected");
  const accepted = { ...cookie("accepted-cookie", "Accepted"),
    assessment: { purpose: "analytics", kind: "possibleIssue", label: "Possible issue", reasonCode: "analyticsWithoutConsent" } };
  render(<TrackingComparisons kind="cookies" reject={{ status: "Completed", comparison: {
    addedCookies: [added], removedCookies: [removed], remainingCookies: [remaining],
  } }} accept={{ status: "Completed", comparison: {
    addedCookies: [accepted], removedCookies: [], remainingCookies: [],
  } }} />);
  fireEvent.click(screen.getByText(language === "sv" ? "Visa cookiejämförelse" : "Show cookie comparison"));
  const table = screen.getByRole("table");
  const [noRow, yesRow] = within(table).getAllByRole("rowheader").map(header => header.closest("tr"));
  const noButtons = within(noRow).getAllByRole("button");
  const yesButton = within(yesRow).getByRole("button");
  for (const cell of within(yesRow).getAllByRole("cell").slice(1, 3)) {
    expect(cell).toHaveTextContent(/^0$/);
    expect(within(cell).queryByRole("button")).not.toBeInTheDocument();
  }
  expect(table.querySelector(".tracking-cookie-expanded-row")).toBeNull();
  expect(document.querySelector(".tracking-comparison-evidence")).toBeNull();

  noButtons[0].focus();
  fireEvent.click(noButtons[0]);
  let expanded = noRow.nextElementSibling;
  expect(expanded).toHaveClass("tracking-cookie-expanded-row");
  expect(expanded.nextElementSibling).toBe(yesRow);
  expect(expanded.querySelector("td")).toHaveAttribute("colspan", "5");
  expect(expanded.querySelector("section").id).toBe(noButtons[0].getAttribute("aria-controls"));
  expect(noButtons[0]).toHaveFocus();
  expect(noButtons[0].querySelector("[aria-hidden=true]")).toHaveTextContent("▾");
  const addedSummary = within(expanded).getByText(added.name).closest("summary");
  expect(within(addedSummary).queryByTestId("consent-state")).not.toBeInTheDocument();
  fireEvent.click(addedSummary);
  fireEvent.click(within(expanded).getByText(language === "sv" ? "Visa tekniska detaljer" : "Show technical details"));
  expect(within(expanded).getByText(added.path)).toBeVisible();

  fireEvent.click(noButtons[1]);
  expect(table.querySelectorAll(".tracking-cookie-expanded-row")).toHaveLength(1);
  expect(screen.queryByText(added.name)).not.toBeInTheDocument();
  expect(within(noRow.nextElementSibling).getByText(removed.name)).toBeVisible();
  expect(noButtons[0]).toHaveAttribute("aria-expanded", "false");
  expect(noButtons[0].querySelector("[aria-hidden=true]")).toHaveTextContent("▸");

  fireEvent.click(noButtons[2]);
  expect(screen.queryByText(removed.name)).not.toBeInTheDocument();
  expect(within(noRow.nextElementSibling).getByText(remaining.name)).toBeVisible();
  await act(() => changeReportLanguage(language === "sv" ? "en" : "sv"));
  expect(screen.getByRole("columnheader", { name: language === "sv" ? "Observed in both" : "Sågs i båda" })).toBeVisible();
  expect(noButtons[2]).toHaveAttribute("aria-expanded", "true");

  fireEvent.click(yesButton);
  expect(noRow.nextElementSibling).toBe(yesRow);
  expect(yesRow.nextElementSibling).toHaveClass("tracking-cookie-expanded-row");
  const acceptedSummary = within(yesRow.nextElementSibling).getByText(accepted.name).closest("summary");
  expect(acceptedSummary.querySelector(".cookie-assessment-badge")).not.toBeNull();
  expect(screen.queryByText(remaining.name)).not.toBeInTheDocument();
  expect(table.querySelectorAll(".tracking-cookie-expanded-row")).toHaveLength(1);
  fireEvent.click(yesButton);
  expect(table.querySelector(".tracking-cookie-expanded-row")).toBeNull();
  expect(yesButton).toHaveAttribute("aria-expanded", "false");
});
