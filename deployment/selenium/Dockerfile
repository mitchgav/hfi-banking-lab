# The build context contains only the two published .NET projects
# and the entrypoint. No repository history or development secrets.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble

USER root

# Pin a matching Chrome for Testing / ChromeDriver release for linux/amd64.
ARG CHROME_VERSION=159.0.8154.112
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        ca-certificates curl unzip fonts-liberation \
        libasound2t64 libatk1.0-0t64 libatk-bridge2.0-0t64 \
        libatspi2.0-0t64 libcairo2 libcups2t64 libdbus-1-3 \
        libdrm2 libgbm1 libglib2.0-0t64 libgtk-3-0t64 \
        libnspr4 libnss3 libpango-1.0-0 libx11-6 libxcb1 \
        libxcomposite1 libxdamage1 libxext6 libxfixes3 \
        libxkbcommon0 libxrandr2 \
    && rm -rf /var/lib/apt/lists/* \
    && curl --fail --silent --show-error --location --retry 3 \
        "https://storage.googleapis.com/chrome-for-testing-public/${CHROME_VERSION}/linux64/chrome-linux64.zip" \
        --output /tmp/chrome.zip \
    && curl --fail --silent --show-error --location --retry 3 \
        "https://storage.googleapis.com/chrome-for-testing-public/${CHROME_VERSION}/linux64/chromedriver-linux64.zip" \
        --output /tmp/chromedriver.zip \
    && unzip -q /tmp/chrome.zip -d /opt \
    && unzip -q /tmp/chromedriver.zip -d /opt \
    && mv /opt/chrome-linux64 /opt/chrome \
    && mv /opt/chromedriver-linux64 /opt/chromedriver \
    && rm /tmp/chrome.zip /tmp/chromedriver.zip \
    && /opt/chrome/chrome --version \
    && /opt/chromedriver/chromedriver --version

WORKDIR /app
COPY portal/ /app/portal/
COPY automation/ /app/automation/
COPY --chmod=755 run-worker.sh /app/run-worker.sh

# The official .NET image provides an unprivileged app user.
RUN mkdir -p /app/artifacts/demo-runs \
    && chown -R app:app /app/artifacts

USER app
ENTRYPOINT ["/app/run-worker.sh"]
