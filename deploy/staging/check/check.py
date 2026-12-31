"""Checks the staging site (D99), or the real site while it is a showcase (D133), in a real browser: the home page opens and
an account signs in and out.

Reads SITE_URL, CHECK_EMAIL and CHECK_PASSWORD from the environment. Exits 1, with the reason, when something fails.
The pages work only over their live connection, so this also shows that Blazor's script and the proxy's WebSockets work.
"""
import os
import sys

from playwright.sync_api import Error, expect, sync_playwright

SITE = os.environ["SITE_URL"]
# Milliseconds for each step. The website may have started just now, and other machines on the same host can take the VM's
# processor for a while: the first live connection took 100 seconds once. A slow minute must not undo a good update.
WAIT = 120_000


def check(page):
    sockets, problems = [], []
    page.on("websocket", lambda socket: sockets.append(socket.url))
    page.on("pageerror", lambda error: problems.append(f"script error: {error}"))
    page.on("response", lambda answer: answer.status >= 400 and problems.append(f"{answer.status} for {answer.url.split('?')[0]}"))

    step = "the home page"
    try:
        page.goto(SITE + "/", timeout=WAIT)
        expect(page.locator("h1").first).to_be_visible(timeout=WAIT)
        if not sockets:
            problems.append("the page does not use a WebSocket")
        print(f"OK: {step} ({page.title()})")

        step = "signing in"
        page.goto(SITE + "/login", timeout=WAIT)
        page.fill("#email", os.environ["CHECK_EMAIL"], timeout=WAIT)
        page.fill("#password", os.environ["CHECK_PASSWORD"], timeout=WAIT)
        page.click(".login-form button[type=submit]", timeout=WAIT)
        page.wait_for_url(lambda url: url.split("?")[0].endswith(("/dashboard", "/welcome")), timeout=WAIT)
        if "/welcome" in page.url:  # a student's first sign-in starts with the profile
            page.goto(SITE + "/dashboard", timeout=WAIT)
        expect(page.locator(".signout-btn").first).to_be_visible(timeout=WAIT)
        print(f"OK: {step} ({page.title()})")

        step = "signing out"
        page.locator(".signout-btn").first.click(timeout=WAIT)
        page.wait_for_url(lambda url: "/dashboard" not in url, timeout=WAIT)
        print(f"OK: {step}")
    except (AssertionError, Error) as error:
        shown = page.locator("[role=alert]").all_inner_texts()
        problems.append(f"{step} failed at {page.url.split('?')[0]}: {str(error).splitlines()[0]} {' '.join(shown)}".strip())
    return problems


def main():
    with sync_playwright() as playwright:
        browser = playwright.chromium.launch()
        # The staging site's certificate is made on its VM and no browser knows it. Both scripts check theirs with curl.
        page = browser.new_context(ignore_https_errors=True, locale="en-GB").new_page()
        problems = check(page)
        browser.close()
    for problem in problems:
        print(f"FAILED: {problem}", file=sys.stderr)
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
