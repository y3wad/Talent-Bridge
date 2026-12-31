"""Shows that two visitors of the real site have separate limits (D70, D133), and that nobody can choose their own address.

    visitors.py fill <email>    wrong sign-ins until the site says that there were too many, and once more with an invented
                                X-Forwarded-For: the limit must stay
    visitors.py other <email>   from another network, with the same email: the usual answer to a wrong password

Run it twice, on two machines with different public addresses. Use an invented address ending in .test; the backend counts
wrong sign-ins for each pair of email and network address, 10 in 15 minutes. Needs Playwright; SITE_URL names another site.
"""
import os
import sys

from playwright.sync_api import sync_playwright

SITE = os.environ.get("SITE_URL", "https://talentbridge.company")
WAIT = 60_000


def wrong_sign_in(browser, email, forged=None):
    """True when the site refuses because of too many attempts, False when it only says that the password is wrong."""
    context = browser.new_context(ignore_https_errors=True, extra_http_headers={"X-Forwarded-For": forged} if forged else {})
    page = context.new_page()
    page.goto(SITE + "/login", timeout=WAIT)
    page.fill("#email", email, timeout=WAIT)
    page.fill("#password", "a-wrong-password", timeout=WAIT)
    page.click(".login-form button[type=submit]", timeout=WAIT)
    problem = page.locator(".api-problem").first
    problem.wait_for(timeout=WAIT)
    limited = "warn" in problem.get_attribute("class").split()
    context.close()
    return limited


def main():
    if len(sys.argv) != 3 or sys.argv[1] not in ("fill", "other") or not sys.argv[2].endswith(".test"):
        sys.exit(__doc__)
    part, email = sys.argv[1:]
    with sync_playwright() as playwright:
        browser = playwright.chromium.launch()
        if part == "other":
            if wrong_sign_in(browser, email):
                sys.exit("FAILED: this visitor is limited by another visitor's attempts")
            print("OK: this visitor has a limit of its own")
            return
        attempts = 1
        while not wrong_sign_in(browser, email):
            attempts += 1
            if attempts > 12:
                sys.exit("FAILED: 12 wrong sign-ins, and no limit")
        print(f"OK: attempt {attempts} was refused")
        if not wrong_sign_in(browser, email, forged="198.51.100.77"):
            sys.exit("FAILED: an invented X-Forwarded-For got around the limit")
        print("OK: an invented X-Forwarded-For does not help")


if __name__ == "__main__":
    main()
