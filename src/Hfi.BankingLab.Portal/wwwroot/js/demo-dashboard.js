
"use strict";

(() => {
    const dashboard = document.getElementById("demo-dashboard");

    if (!dashboard) {
        return;
    }

    const runId = dashboard.dataset.runId;
    const pollIntervalMs = 1000;
    const maxConsecutiveFailures = 10;
    // Azure can require additional time to pull the worker image.
    const startupTimeoutMs = 300000;
    const staleTimeoutMs = 90000;
    const maxMonitoringMs = 550000;
    const monitoringStartedAt = Date.now();
    let hasSnapshot = false;
    let lastUpdate = null;
    let lastChangeAt = monitoringStartedAt;

    const launchForm = document.getElementById("launch-demo-form");
    const launchButton = document.getElementById("launch-demo-button");

    launchForm?.addEventListener("submit", () => {
        launchButton.disabled = true;
        launchButton.textContent = "Launching...";
    });

    window.addEventListener("pageshow", () => {
        if (launchButton) {
            launchButton.disabled = false;
            launchButton.textContent = "Run Live Demonstration";
        }
    });

    const elements = {
        status: document.getElementById("run-status"),
        verified: document.getElementById("metric-verified"),
        duration: document.getElementById("metric-duration"),
        manual: document.getElementById("metric-manual"),
        failures: document.getElementById("metric-failures"),
        progressMessage: document.getElementById("progress-message"),
        percentage: document.getElementById("progress-percentage"),
        progressBar: document.getElementById("execution-progress"),
        screenshot: document.getElementById("browser-screenshot"),
        placeholder: document.getElementById("browser-placeholder"),
        browserStage: document.getElementById("browser-stage"),
        screenshotCount: document.getElementById("screenshot-count"),
        eventCount: document.getElementById("event-count"),
        log: document.getElementById("execution-log")
    };

    const reviewRows = new Map(
        Array.from(
            document.querySelectorAll(".demo-review[data-review-id]")
        ).map(row => [
            Number(row.dataset.reviewId),
            row
        ])
    );

    const totalReviews = reviewRows.size;

    let consecutiveFailures = 0;
    let lastLoggedSequence = 0;
    let lastScreenshot = null;
    let pollingStopped = false;

    if (!runId) {
        return;
    }

    const apiBase =
        `/api/demo/runs/${encodeURIComponent(runId)}`;

    // Execution monitoring

    async function pollProgress() {
        if (pollingStopped) {
            return;
        }

        if (Date.now() - monitoringStartedAt >= maxMonitoringMs) {
            pollingStopped = true;
            elements.status.textContent = "Monitoring expired";
            elements.progressMessage.textContent =
                "The monitoring session expired. Start a new demonstration when available.";
            return;
        }

        try {
            const response = await fetch(
                `${apiBase}/progress`,
                {
                    cache: "no-store",
                    signal: AbortSignal.timeout(5000)
                }
            );

            if (response.status === 404 && !hasSnapshot) {
                if (Date.now() - monitoringStartedAt >= startupTimeoutMs) {
                    pollingStopped = true;
                    elements.status.textContent = "Startup not confirmed";
                    elements.progressMessage.textContent =
                        "No execution artifacts received. Refresh to reconnect.";
                    return;
                }

                consecutiveFailures = 0;
                elements.status.textContent = "Initializing";
                elements.progressMessage.textContent =
                    "Waiting for the automation worker to publish progress.";
                window.setTimeout(pollProgress, pollIntervalMs);
                return;
            }

            if (!response.ok) {
                throw new Error(
                    `Progress request failed: ${response.status}`
                );
            }

            const snapshot = await response.json();

            if (!Array.isArray(snapshot.events)) {
                throw new Error("Invalid progress snapshot.");
            }

            hasSnapshot = true;
            renderSnapshot(snapshot);

            consecutiveFailures = 0;

            if (
                snapshot.status === "Succeeded" ||
                snapshot.status === "Failed"
            ) {
                pollingStopped = true;
                return;
            }

            // A terminated worker may not have been able to write its
            // final JSON. Never display an unchanging run as active forever.
            if (snapshot.updatedAt !== lastUpdate) {
                lastUpdate = snapshot.updatedAt;
                lastChangeAt = Date.now();
            }
            else if (Date.now() - lastChangeAt >= staleTimeoutMs) {
                pollingStopped = true;
                elements.status.textContent = "Progress interrupted";
                elements.progressMessage.textContent =
                    "No recent progress. The worker may have stopped or been delayed.";
                return;
            }
        }
        catch (error) {
            consecutiveFailures++;

            elements.status.textContent =
                "Connection interrupted";

            elements.progressMessage.textContent =
                `Retrying connection (${consecutiveFailures}/${maxConsecutiveFailures})`;

            console.warn("Demo progress polling:", error);

            if (consecutiveFailures >= maxConsecutiveFailures) {
                pollingStopped = true;

                elements.status.textContent =
                    "Monitoring stopped";

                elements.progressMessage.textContent =
                    "Unable to retrieve progress. Refresh to reconnect.";

                return;
            }
        }

        // Schedule the next request only after the current
        // request completes, preventing overlapping polls.
        window.setTimeout(pollProgress, pollIntervalMs);
    }

    // Snapshot rendering

    function renderSnapshot(snapshot) {
        const events = [...snapshot.events].sort(
            (a, b) => a.sequence - b.sequence
        );

        const reviews = buildReviewStates(events);

        renderMetrics(snapshot, events, reviews);
        renderReviewResults(reviews);
        renderScreenshot(events);
        renderExecutionLog(events);
    }

    // Derive review state from the execution event history.

    function buildReviewStates(events) {
        const reviews = new Map();

        for (const reviewId of reviewRows.keys()) {
            reviews.set(reviewId, {
                status: "Pending",
                recommendation: null,
                findings: []
            });
        }

        for (const event of events) {
            const review = reviews.get(event.reviewId);

            if (!review) {
                continue;
            }

            switch (event.stage) {
                case "ReviewExtracted":
                    review.status = "Processing";
                    break;

                case "ReviewEvaluated":
                    // The current telemetry contract stores
                    // recommendations in the event message.
                    if (event.message.includes(
                        "Recommendation: ManualReview"
                    )) {
                        review.recommendation = "Manual review";
                    }
                    else if (event.message.includes(
                        "Recommendation: RoutineReview"
                    )) {
                        review.recommendation = "Routine review";
                    }
                    break;

                case "BusinessFinding":
                    if (event.level === "Warning") {
                        if (!review.findings.includes(event.message)) {
                            review.findings.push(event.message);
                        }
                    }
                    break;

                case "FormPopulated":
                    review.status = "Entering findings";
                    break;

                case "ReviewSubmitted":
                    review.status = "Submitted";
                    break;

                case "SubmissionVerified":
                    review.status = "Verified";
                    break;

                case "SubmissionRejected":
                    review.status = "Rejected";
                    break;

                case "TechnicalFailure":
                    review.status = "Failed";
                    break;
            }
        }

        return reviews;
    }

    // Execution metrics and progress

    function renderMetrics(snapshot, events, reviews) {
        const states = Array.from(reviews.values());

        const verified = states.filter(
            review => review.status === "Verified"
        ).length;

        const manual = states.filter(
            review => review.recommendation === "Manual review"
        ).length;

        const failures = events.filter(
            event =>
                event.stage === "TechnicalFailure" ||
                event.stage === "FatalError"
        ).length;

        const percentage = totalReviews > 0
            ? Math.round((verified / totalReviews) * 100)
            : 0;

        const elapsedSeconds = calculateDuration(snapshot);

        elements.verified.textContent =
            `${verified} / ${totalReviews}`;

        elements.duration.textContent =
            `${elapsedSeconds.toFixed(2)}s`;

        elements.manual.textContent = manual;
        elements.failures.textContent = failures;

        elements.percentage.textContent =
            `${percentage}%`;

        elements.progressBar.style.width =
            `${percentage}%`;

        elements.progressBar.setAttribute(
            "aria-valuenow",
            String(percentage)
        );

        const latestEvent = events.at(-1);

        elements.progressMessage.textContent =
            latestEvent?.message || "Initializing execution";

        switch (snapshot.status) {
            case "Succeeded":
                elements.status.textContent = "Completed";
                break;

            case "Failed":
                elements.status.textContent = "Failed";
                break;

            default:
                elements.status.textContent = "Running";
                break;
        }
    }

    function calculateDuration(snapshot) {
        const startedAt = Date.parse(snapshot.startedAt);
        const updatedAt = Date.parse(snapshot.updatedAt);

        if (
            !Number.isFinite(startedAt) ||
            !Number.isFinite(updatedAt)
        ) {
            return 0;
        }

        return Math.max(
            0,
            (updatedAt - startedAt) / 1000
        );
    }

    // Individual credit review results

    function renderReviewResults(reviews) {
        for (const [reviewId, review] of reviews) {
            const row = reviewRows.get(reviewId);

            if (!row) {
                continue;
            }

            const status = row.querySelector(".review-status");
            const finding = row.querySelector(".review-finding");

            status.textContent = review.status;

            if (review.findings.length > 0) {
                finding.textContent =
                    review.findings.join(" | ");
            }
            else {
                finding.textContent =
                    review.recommendation || "Awaiting evaluation";
            }

            row.classList.remove(
                "is-processing",
                "is-verified",
                "is-failed"
            );

            switch (review.status) {
                case "Verified":
                    row.classList.add("is-verified");
                    break;

                case "Failed":
                case "Rejected":
                    row.classList.add("is-failed");
                    break;

                case "Processing":
                case "Entering findings":
                case "Submitted":
                    row.classList.add("is-processing");
                    break;
            }
        }
    }

    // Selenium browser capture viewer

    function renderScreenshot(events) {
        const captures = events.filter(
            event => typeof event.screenshot === "string"
        );

        elements.screenshotCount.textContent =
            `${captures.length} captures`;

        const latest = captures.at(-1);

        if (!latest || latest.screenshot === lastScreenshot) {
            return;
        }

        const fileName = latest.screenshot.split("/").at(-1);

        if (!/^[0-9]{4,10}\.png$/.test(fileName)) {
            return;
        }

        const imageUrl =
            `${apiBase}/screenshots/${encodeURIComponent(fileName)}`;

        // Preload the next screenshot before replacing
        // the currently displayed browser capture.
        const image = new Image();

        image.onload = () => {
            if (lastScreenshot !== latest.screenshot) {
                return;
            }

            elements.screenshot.src = imageUrl;
            elements.screenshot.hidden = false;
            elements.placeholder.hidden = true;

            elements.browserStage.textContent =
                `${formatStage(latest.stage)} · Event ${latest.sequence}`;
        };

        image.onerror = () => {
            if (lastScreenshot === latest.screenshot) {
                lastScreenshot = null;
            }

            console.warn(
                "Unable to load browser capture:",
                fileName
            );
        };

        lastScreenshot = latest.screenshot;
        image.src = imageUrl;
    }

    function formatStage(stage) {
        return stage.replace(
            /([a-z])([A-Z])/g,
            "$1 $2"
        );
    }

    // Append new execution events without rebuilding the log.

    function renderExecutionLog(events) {
        elements.eventCount.textContent =
            `${events.length} events`;

        const newEvents = events.filter(
            event => event.sequence > lastLoggedSequence
        );

        if (newEvents.length === 0) {
            return;
        }

        const placeholder =
            elements.log.querySelector(".log-placeholder");

        placeholder?.remove();

        const fragment = document.createDocumentFragment();

        for (const event of newEvents) {
            const entry = document.createElement("div");
            entry.className = "log-entry";

            const time = document.createElement("span");
            time.className = "log-time";
            time.textContent = formatTimestamp(event.timestamp);

            const level = document.createElement("span");

            const severity = String(
                event.level || "Info"
            ).toLowerCase();

            const allowedLevels = [
                "info",
                "warning",
                "success",
                "error"
            ];

            level.className = allowedLevels.includes(severity)
                ? `log-${severity}`
                : "log-info";

            level.textContent = severity.toUpperCase();

            const message = document.createElement("span");

            // Treat telemetry as text rather than executable HTML.
            message.textContent = event.message;

            entry.append(time, level, message);
            fragment.appendChild(entry);

            lastLoggedSequence = Math.max(
                lastLoggedSequence,
                event.sequence
            );
        }

        elements.log.appendChild(fragment);

        elements.log.scrollTop =
            elements.log.scrollHeight;
    }

    function formatTimestamp(timestamp) {
        const date = new Date(timestamp);

        if (Number.isNaN(date.getTime())) {
            return "--:--:--";
        }

        return date.toLocaleTimeString(
            "en-GB",
            {
                hour: "2-digit",
                minute: "2-digit",
                second: "2-digit",
                hour12: false
            }
        );
    }

    // Begin monitoring the requested execution.

    pollProgress();
})();
