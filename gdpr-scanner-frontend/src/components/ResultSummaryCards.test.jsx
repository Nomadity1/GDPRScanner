import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test, vi } from "vitest";
import { changeReportLanguage } from "../i18n";
import ResultSummaryCards from "./ResultSummaryCards";
import ExternalConnections from "./ExternalConnections";
import FormObservations from "./formComponents/FormObservations";

const item = {
  key: "all", label: "All external domains", count: 4, accessibleLabel: "Show all domains",
  description: "All observed external domains, counted once each.",
};

test("describes a card on focus and closes with Escape without changing the selected view", () => {
  const onSelect = vi.fn();
  const view = render(<ResultSummaryCards items={[item]} selected={null} onSelect={onSelect}
    panelId="panel" headingId="heading" label="Views" />);
  const button = screen.getByRole("button", { name: "Show all domains" });
  expect(button).toHaveAccessibleDescription(item.description);
  expect(screen.queryByRole("tooltip")).not.toBeInTheDocument();
  act(() => button.focus());
  const tooltip = screen.getByRole("tooltip");
  expect(tooltip).toHaveTextContent(item.description);
  expect(button).toHaveAttribute("aria-describedby", tooltip.id);
  expect(onSelect).not.toHaveBeenCalled();
  fireEvent.keyDown(document, { key: "Escape" });
  expect(screen.queryByRole("tooltip")).not.toBeInTheDocument();
  expect(button).toHaveFocus();
  expect(button).toHaveAccessibleDescription(item.description);
  fireEvent.click(button);
  expect(onSelect).toHaveBeenLastCalledWith("all");
  view.rerender(<ResultSummaryCards items={[item]} selected="all" onSelect={onSelect}
    panelId="panel" headingId="heading" label="Views" />);
  expect(button).toHaveAttribute("aria-controls", "panel");
  fireEvent.click(button);
  expect(onSelect).toHaveBeenLastCalledWith(null);
});

test("keeps hovered help open while the pointer moves into the tooltip", async () => {
  vi.useFakeTimers();
  const onSelect = vi.fn();
  const view = render(<ResultSummaryCards items={[item]} onSelect={onSelect} label="Views" />);
  try {
    const button = screen.getByRole("button", { name: "Show all domains" });
    fireEvent.pointerEnter(button, { pointerType: "mouse" });
    const tooltip = screen.getByRole("tooltip");
    fireEvent.pointerLeave(button, { pointerType: "mouse" });
    fireEvent.pointerEnter(tooltip, { pointerType: "mouse" });
    await act(async () => { await vi.advanceTimersByTimeAsync(200); });
    expect(screen.getByRole("tooltip")).toBeInTheDocument();
    fireEvent.pointerLeave(tooltip, { pointerType: "mouse" });
    await act(async () => { await vi.advanceTimersByTimeAsync(200); });
    expect(screen.queryByRole("tooltip")).not.toBeInTheDocument();
    expect(onSelect).not.toHaveBeenCalled();
  } finally { view.unmount(); vi.useRealTimers(); }
});

test("touch opens the normal view and retains help until tapping outside", () => {
  const onSelect = vi.fn();
  render(<ResultSummaryCards items={[item]} selected={null} onSelect={onSelect} label="Views" />);
  const button = screen.getByRole("button", { name: "Show all domains" });
  fireEvent(button, Object.assign(new Event("pointerdown", { bubbles: true }), { pointerType: "touch" }));
  fireEvent.click(button);
  expect(onSelect).toHaveBeenCalledExactlyOnceWith("all");
  expect(screen.getByRole("tooltip")).toHaveTextContent(item.description);
  fireEvent(document.body, Object.assign(new Event("pointerdown", { bubbles: true }), { pointerType: "touch" }));
  expect(screen.queryByRole("tooltip")).not.toBeInTheDocument();
  expect(onSelect).toHaveBeenCalledTimes(1);
});

test.each(["sv", "en"])("provides distinct explanations on all eight actual cards in %s", async language => {
  await changeReportLanguage(language);
  render(<>
    <ExternalConnections result={{ observations: [] }} requestsByState={{ BeforeConsent: [] }} />
    <FormObservations />
  </>);
  const groups = [
    screen.getByRole("group", { name: language === "sv" ? "Välj vy för externa anslutningar" : "Choose an external connections view" }),
    screen.getByRole("group", { name: language === "sv" ? "Välj formuläröversikt" : "Choose a form overview" }),
  ];
  const expected = language === "sv" ? [
    /Varje domän räknas en gång/, /Samma tjänst kan använda flera domäner/,
    /före valet eller efter NEJ/, /De kan också behöva kontrolleras/,
    /En bokningslänk räknas inte som ett formulär/, /Även dolda tekniska fält kan ingå/,
    /utan koppling till ett identifierat formulär/, /Okända destinationer räknas inte in/,
  ] : [
    /Each domain is counted once/, /One service can use several domains/,
    /before the choice or after No/, /They may also need to be checked/,
    /A booking link does not count as a form/, /Hidden technical fields may also be included/,
    /without a connection to an identified form/, /Unknown destinations are not counted/,
  ];
  const cards = groups.flatMap(group => within(group).getAllByRole("button"));
  expect(cards).toHaveLength(8);
  expect(new Set(cards.map(button => button.getAttribute("aria-describedby"))).size).toBe(8);
  for (const [index, button] of cards.entries()) {
    const pressed = button.getAttribute("aria-pressed");
    expect(button).toHaveAccessibleDescription(expected[index]);
    act(() => button.focus());
    expect(screen.getByRole("tooltip")).toHaveTextContent(expected[index]);
    expect(button).toHaveAttribute("aria-pressed", pressed);
    fireEvent.keyDown(document, { key: "Escape" });
  }

  act(() => cards[0].focus());
  // Move focus away and back to reopen help after Escape.
  act(() => cards[1].focus());
  act(() => cards[0].focus());
  await act(() => changeReportLanguage(language === "sv" ? "en" : "sv"));
  expect(screen.getByRole("tooltip")).toHaveTextContent(language === "sv"
    ? /Each domain is counted once/ : /Varje domän räknas en gång/);
});
