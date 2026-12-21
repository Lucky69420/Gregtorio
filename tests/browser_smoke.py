"""Run against the published wwwroot using Playwright and Chromium."""
import os
import sys
from playwright.sync_api import sync_playwright, expect

with sync_playwright() as pw:
    browser = pw.chromium.launch(executable_path=os.getenv("CHROMIUM"))
    page = browser.new_page(viewport={"width": 1000, "height": 700})
    errors = []
    page.on("pageerror", lambda error: errors.append(str(error)))
    page.on("console", lambda msg: print(msg.text[:600]) if msg.type == 'error' else None)
    page.goto(sys.argv[1])
    result = page.locator("#result")
    expect(page.locator("#save")).to_be_enabled(timeout=30000)
    page.keyboard.press("r")
    page.mouse.click(460, 230)
    expect(result).to_have_text("Placed")
    page.mouse.click(540, 230)
    expect(result).to_have_text("Occupied")
    page.click("#save")
    expect(result).to_have_text("Saved in this browser")
    page.mouse.click(540, 230, button="right")
    expect(result).to_have_text("Removed")
    page.keyboard.down("d")
    expect(page.locator("#coords")).not_to_have_text("TERRA 0, 0")
    page.keyboard.up("d")
    page.reload()
    page.click("#load")
    expect(result).to_have_text("Loaded")
    expect(page.locator("#coords")).to_have_text("TERRA 0, 0")
    page.mouse.wheel(0, -100)
    page.mouse.move(450, 206)
    expect(page.locator("#target")).to_have_text("Occupied")
    page.mouse.click(500, 350)
    expect(result).to_have_text("Player in footprint")
    assert not errors, errors
    print("Browser smoke PASS")
    browser.close()
