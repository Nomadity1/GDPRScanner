import { fireEvent, render, screen } from "@testing-library/react";
import { expect, test, vi } from "vitest";
import MeasurementInfo from "./MeasurementInfo";

test("opens measurement information on demand and restores focus when closed", () => {
  render(<details><summary>Technical details <MeasurementInfo inline /></summary><p>Request data</p></details>);
  const button = screen.getByRole("button", { name: "About the measurement" });
  const dialog = screen.getByRole("dialog", { hidden: true });
  // jsdom does not implement the native dialog methods; browsers provide focus containment and Escape.
  dialog.showModal = vi.fn(() => dialog.setAttribute("open", ""));
  dialog.close = vi.fn(() => {
    dialog.removeAttribute("open");
    fireEvent(dialog, new Event("close"));
  });
  expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  expect(button).toHaveAttribute("aria-controls", dialog.id);
  fireEvent.click(button);
  expect(screen.getByRole("dialog", { name: "About the measurement" })).toBeVisible();
  expect(button.closest("details")).not.toHaveAttribute("open");
  expect(dialog.parentElement).toBe(document.body);
  expect(screen.getByText(/A request not being observed does not automatically mean/)).toBeVisible();
  fireEvent.click(screen.getByRole("button", { name: "Close" }));
  expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  expect(button).toHaveFocus();
});
