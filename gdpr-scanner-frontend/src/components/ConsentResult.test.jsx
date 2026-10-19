import { render, screen } from "@testing-library/react";
import { expect, test } from "vitest";
import ConsentResult from "./ConsentResult";

test.each([
  [true, true], [true, false], [false, true], [false, false],
])("shows detected banner and control availability (%s, %s)", (accept, reject) => {
  render(<ConsentResult consent={{ detectionStatus: "Detected", acceptControlDetected: accept, rejectControlDetected: reject }} />);
  expect(screen.getByText("A cookie or consent banner was detected.")).toBeInTheDocument();
  expect(screen.getByText("Accept control").nextElementSibling).toHaveTextContent(accept ? /^Detected$/ : /^Not detected$/);
  expect(screen.getByText("Direct Reject control").nextElementSibling).toHaveTextContent(reject ? /^Detected$/ : /^Not detected$/);
  // These labels describe evidence; they are not buttons for changing website consent.
  expect(screen.queryByRole("button")).not.toBeInTheDocument();
});

test("distinguishes missing data from a search that detected no banner", () => {
  const { rerender } = render(<ConsentResult consent={null} />);
  expect(screen.getByText("Consent result is not available for this scan.")).toBeInTheDocument();
  rerender(<ConsentResult consent={{ detectionStatus: "NotDetected" }} />);
  expect(screen.getByText("No cookie or consent banner was detected on the scanned page.")).toBeInTheDocument();
  expect(screen.queryByText("Accept control")).not.toBeInTheDocument();
  expect(screen.queryByRole("alert")).not.toBeInTheDocument();
});

test.each([null, "", "   ", "Consent check timed out."])("shows failure without claiming the banner is absent (%s)", (errorMessage) => {
  render(<ConsentResult consent={{ detectionStatus: "Failed", errorMessage }} />);
  expect(screen.getByRole("alert")).toHaveTextContent(errorMessage?.trim() || "Consent detection could not be completed.");
  expect(screen.queryByText("Accept control")).not.toBeInTheDocument();
  expect(screen.queryByText("No cookie or consent banner was detected on the scanned page.")).not.toBeInTheDocument();
});

test("handles an unknown status without presenting it as a detection result", () => {
  render(<ConsentResult consent={{ detectionStatus: "Unexpected" }} />);
  expect(screen.getByText("Unknown status")).toBeInTheDocument();
  expect(screen.queryByText("Accept control")).not.toBeInTheDocument();
});
