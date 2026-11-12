import { fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import ConsentResult from "./ConsentResult";

test.each([
  [true, true], [true, false], [false, true], [false, false],
])("shows detected banner and control availability (%s, %s)", (accept, reject) => {
  render(<ConsentResult consent={{ detectionStatus: "Detected", acceptControlDetected: accept, rejectControlDetected: reject }} />);
  const table = within(screen.getByRole("table", { name: "Cookie banner" }));
  expect(within(table.getByRole("row", { name: /Cookie banner found/ })).getByText("Found")).toBeVisible();
  const acceptStatus = within(table.getByRole("row", { name: /Option to accept/ }));
  const rejectStatus = within(table.getByRole("row", { name: /Option to reject/ }));
  expect(acceptStatus.getByText(accept ? "Found" : "Not found")).toBeVisible();
  expect(rejectStatus.getByText(reject ? "Found" : "Not found")).toBeVisible();
  expect(acceptStatus.getByText(accept ? "✓" : "✕")).toHaveAttribute("aria-hidden", "true");
  expect(rejectStatus.getByText(reject ? "✓" : "✕")).toHaveAttribute("aria-hidden", "true");
  // These labels describe evidence; they are not buttons for changing website consent.
  expect(screen.queryByRole("button")).not.toBeInTheDocument();
});

test("distinguishes missing data from a search that detected no banner", () => {
  const { rerender } = render(<ConsentResult consent={null} />);
  expect(screen.getByText("Result unavailable")).toBeVisible();
  rerender(<ConsentResult consent={{ detectionStatus: "NotDetected" }} />);
  expect(screen.getByText("Not found")).toBeVisible();
  expect(within(screen.getByRole("row", { name: /Option to accept/ })).getByText("Not assessed")).toBeVisible();
  expect(screen.queryByRole("alert")).not.toBeInTheDocument();
});

test.each([null, "", "   ", "Consent check timed out."])("shows failure without claiming the banner is absent (%s)", (errorMessage) => {
  render(<ConsentResult consent={{ detectionStatus: "Failed", errorMessage }} />);
  expect(screen.getByRole("alert")).toHaveTextContent("Could not check");
  expect(within(screen.getByRole("row", { name: /Option to accept/ })).getByText("Not assessed")).toBeVisible();
  expect(screen.queryByText("Not found")).not.toBeInTheDocument();
  if (errorMessage?.trim()) {
    expect(screen.getByText(errorMessage)).not.toBeVisible();
    fireEvent.click(screen.getByText("Show error details"));
    expect(screen.getByText(errorMessage)).toBeVisible();
  } else {
    expect(screen.queryByText("Show error details")).not.toBeInTheDocument();
  }
});

test("handles an unknown status without presenting it as a detection result", () => {
  render(<ConsentResult consent={{ detectionStatus: "Unexpected" }} />);
  expect(screen.getByText("Unknown status")).toBeVisible();
  expect(within(screen.getByRole("row", { name: /Option to accept/ })).getByText("Not assessed")).toBeVisible();
});

test("shows whether rejection through settings could be confirmed", () => {
  const consent = { detectionStatus: "Detected", rejectControlDetected: false, settingsControlDetected: true };
  const { rerender } = render(<ConsentResult consent={consent} reject={{ status: "SettingsUnsupported" }} />);
  expect(within(screen.getByRole("row", { name: /Option to reject/ })).getByText("Could not confirm")).toBeVisible();

  rerender(<ConsentResult consent={consent} reject={{ status: "Completed", rejectionMethod: "SettingsFlow" }} />);
  expect(within(screen.getByRole("row", { name: /Option to reject/ })).getByText("Found")).toBeVisible();
});
