"""Verify the genuine end-to-end Selenium results before publishing an image."""
import json
import re
import sys
from pathlib import Path

root = Path(sys.argv[1])
run_id = sys.argv[2]
progress = json.loads((root / "progress.json").read_text(encoding="utf-8"))
assert progress["runId"] == run_id, "Run identifier mismatch"
assert progress["status"] == "Succeeded", "Automation did not succeed"

events = progress["events"]
verified = [event["reviewId"] for event in events
            if event["stage"] == "SubmissionVerified"]
assert sorted(verified) == [1001, 1002, 1003, 1004, 1005], verified
assert not any(event["stage"] in {
    "TechnicalFailure", "FatalError", "SubmissionRejected"
} for event in events), "Execution reported an error"

recommendations = {
    event["reviewId"]: event["message"].split(": ", 1)[1].split(".", 1)[0]
    for event in events if event["stage"] == "ReviewEvaluated"
}
assert recommendations == {
    1001: "RoutineReview", 1002: "ManualReview", 1003: "ManualReview",
    1004: "ManualReview", 1005: "ManualReview"
}, recommendations

captures = [event["screenshot"] for event in events if event["screenshot"]]
assert len(captures) >= 23, "Expected genuine browser captures throughout the run"
for name in captures:
    assert re.fullmatch(r"screenshots/[0-9]{4,10}\.png", name), name
    screenshot = root / name
    assert screenshot.read_bytes().startswith(b"\x89PNG\r\n\x1a\n"), name

print(f"Linux smoke test passed: 5 verified submissions, {len(captures)} screenshots.")
