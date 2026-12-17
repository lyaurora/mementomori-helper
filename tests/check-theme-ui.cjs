// Uses the project's existing Playwright installation; never invokes game actions.
const { chromium } = require('playwright');
const assert = require('node:assert/strict');

(async () => {
    const url = process.argv[2] || 'http://127.0.0.1:5290';
    const browser = await chromium.launch({ headless: true, args: ['--no-sandbox'] });
    const errors = [];
    const checkScheme = (page, expected) => page.waitForFunction(value =>
        getComputedStyle(document.documentElement).getPropertyValue('--mud-native-html-color-scheme').trim() === value, expected);
    const pressed = (page, name) => page.locator(`.app-segment button[aria-pressed="true"][aria-label="外观：${name}"]`).waitFor();
    const choose = (page, name) => page.locator(`.app-segment button[aria-label="外观：${name}"]`).click();
    try {
        // Pre-interactive boot must already apply the stored dark palette while locking controls,
        // and interactive sidebar navigation afterward must preserve dark mode.
        const navigating = await browser.newPage({ colorScheme: 'light', locale: 'zh-CN' });
        navigating.on('pageerror', e => errors.push(e.message));
        await navigating.addInitScript(() => localStorage.setItem('mementomori.theme', 'dark'));
        let releaseConnection;
        const connectionGate = new Promise(resolve => { releaseConnection = resolve; });
        await navigating.route('**/_blazor/negotiate**', async route => {
            await connectionGate;
            await route.continue();
        });
        try {
            await navigating.goto(`${url}/Settings`, { waitUntil: 'domcontentloaded' });
            await navigating.waitForFunction(() => window.Blazor !== undefined);
            assert(await navigating.evaluate(() => document.documentElement.classList.contains('app-booting')));
            assert(await navigating.getByTestId('theme-toggle').isDisabled());
            await checkScheme(navigating, 'dark');
            assert.equal(await navigating.evaluate(() => document.documentElement.dataset.theme), 'dark');
        } finally { releaseConnection(); }
        await navigating.waitForFunction(() => !document.documentElement.classList.contains('app-booting'));
        await pressed(navigating, '深色');
        for (const path of ['Chat', 'Settings']) {
            await navigating.locator(`.app-nav a[href$="${path}" i]`).click();
            await navigating.waitForURL(`**/${path}`);
            await checkScheme(navigating, 'dark');
            assert.equal(await navigating.evaluate(() => document.documentElement.dataset.theme), 'dark');
        }
        await navigating.locator('.app-nav a[href$="Chat" i]').click();
        await navigating.waitForSelector('.chat-channels');
        await checkScheme(navigating, 'dark');
        await navigating.close();

        // Hold back Blazor completely: the first rendered page must already use the right palette.
        for (const [system, saved, expected] of [['dark', null, 'dark'], ['light', 'dark', 'dark'], ['dark', 'light', 'light']]) {
            const initial = await browser.newPage({ colorScheme: system, locale: 'zh-CN' });
            if (saved) await initial.addInitScript(value => localStorage.setItem('mementomori.theme', value), saved);
            await initial.route(/\/_framework\/blazor\.web[^/]*\.js$/, route => route.abort());
            await initial.goto(`${url}/Chat`, { waitUntil: 'domcontentloaded' });
            await checkScheme(initial, expected);
            assert(await initial.getByTestId('theme-toggle').isDisabled(), 'Theme test unexpectedly started Blazor');
            if (!saved) {
                await initial.emulateMedia({ colorScheme: 'light' });
                await checkScheme(initial, 'light');
            }
            await initial.close();
        }
        const page = await browser.newPage({ colorScheme: 'dark', locale: 'zh-CN', viewport: { width: 1440, height: 1000 } });
        page.on('pageerror', e => errors.push(e.message));
        await page.goto(`${url}/Settings`);
        await checkScheme(page, 'dark');
        await pressed(page, '跟随系统');
        const contrast = await page.evaluate(() => {
            const style = getComputedStyle(document.documentElement);
            const toRgb = raw => {
                const value = raw.trim();
                const hex = value.match(/^#([0-9a-f]{6})$/i);
                if (hex) return [0, 2, 4].map(i => parseInt(hex[1].slice(i, i + 2), 16));
                return value.match(/[\d.]+/g).slice(0, 3).map(Number);
            };
            const luminance = cssVar => {
                const rgb = toRgb(style.getPropertyValue(cssVar))
                    .map(n => n / 255).map(n => n <= .04045 ? n / 12.92 : ((n + .055) / 1.055) ** 2.4);
                return rgb[0] * .2126 + rgb[1] * .7152 + rgb[2] * .0722;
            };
            const ratio = (a, b) => (Math.max(luminance(a), luminance(b)) + .05) / (Math.min(luminance(a), luminance(b)) + .05);
            return {
                text: ratio('--mud-palette-text-primary', '--mud-palette-surface'),
                secondary: ratio('--mud-palette-text-secondary', '--mud-palette-surface'),
                primarySolid: ratio('--app-primary-solid', '--app-primary-solid-ink'),
                mutedOverlay: ratio('--app-text-3', '--app-surface-overlay'),
            };
        });
        assert(Object.values(contrast).every(value => value >= 4.5), `Dark theme text has insufficient contrast: ${JSON.stringify(contrast)}`);
        const activeNav = await page.locator('.app-nav .mud-nav-link.active').evaluate(el => {
            const s = getComputedStyle(el);
            return { color: s.color, backgroundColor: s.backgroundColor, fontWeight: s.fontWeight };
        });
        assert.equal(activeNav.color, 'rgb(255, 214, 170)', `Unexpected dark active nav color: ${activeNav.color}`);
        assert.equal(activeNav.backgroundColor, 'rgb(73, 61, 49)', `Unexpected dark active nav background: ${activeNav.backgroundColor}`);
        assert.equal(activeNav.fontWeight, '600', `Unexpected dark active nav font-weight: ${activeNav.fontWeight}`);
        await page.locator('.app-header .app-language-select .mud-input').click();
        const selectedPopoverItem = page.locator('.mud-popover-open .mud-selected-item').first();
        await selectedPopoverItem.waitFor();
        await page.waitForFunction(() => {
            const el = document.querySelector('.mud-popover-open .mud-selected-item');
            if (!el) return false;
            const s = getComputedStyle(el);
            return s.color === 'rgb(255, 214, 170)' && s.backgroundColor === 'rgb(81, 66, 51)';
        });
        const selectedPopover = await selectedPopoverItem.evaluate(el => {
            const s = getComputedStyle(el);
            return { color: s.color, backgroundColor: s.backgroundColor };
        });
        assert.equal(selectedPopover.color, 'rgb(255, 214, 170)', `Unexpected dark selected popover color: ${selectedPopover.color}`);
        assert.equal(selectedPopover.backgroundColor, 'rgb(81, 66, 51)', `Unexpected dark selected popover background: ${selectedPopover.backgroundColor}`);
        const headerSelectFocusBg = await page.locator('.app-header .app-language-select .mud-input-outlined').evaluate(el => getComputedStyle(el).backgroundColor);
        assert.notEqual(headerSelectFocusBg, 'rgb(48, 44, 40)', 'Header language select darkened to recessed input background on focus');
        await page.keyboard.press('Escape');
        await page.locator('.mud-popover-open').waitFor({ state: 'hidden' });
        await page.emulateMedia({ colorScheme: 'light' });
        await checkScheme(page, 'light');
        await page.emulateMedia({ colorScheme: 'dark' });
        await checkScheme(page, 'dark');

        await choose(page, '浅色');
        await checkScheme(page, 'light');
        await page.emulateMedia({ colorScheme: 'light' });
        await page.emulateMedia({ colorScheme: 'dark' });
        await page.waitForTimeout(200);
        await checkScheme(page, 'light');
        await page.reload();
        await pressed(page, '浅色');
        await checkScheme(page, 'light');

        await choose(page, '深色');
        await checkScheme(page, 'dark');
        await page.emulateMedia({ colorScheme: 'light' });
        await page.waitForTimeout(200);
        await checkScheme(page, 'dark');
        await page.reload();
        await pressed(page, '深色');
        await checkScheme(page, 'dark');

        await choose(page, '跟随系统');
        await checkScheme(page, 'light');
        await page.emulateMedia({ colorScheme: 'dark' });
        await checkScheme(page, 'dark');
        await page.reload();
        await pressed(page, '跟随系统');
        await checkScheme(page, 'dark');
        await page.emulateMedia({ colorScheme: 'light' });
        await checkScheme(page, 'light');
        await page.setViewportSize({ width: 390, height: 844 });
        await page.waitForTimeout(200);
        const header = await page.locator('.app-header').boundingBox();
        assert(header.x >= 0 && header.x + header.width <= 391, 'Theme controls overflow on mobile');
        assert(await page.evaluate(() => Math.max(document.documentElement.scrollWidth, document.body.scrollWidth) <= innerWidth), 'Settings overflow on mobile');
        await choose(page, '深色');
        await checkScheme(page, 'dark');

        const restricted = await browser.newPage({ colorScheme: 'dark', locale: 'zh-CN' });
        restricted.on('pageerror', e => errors.push(e.message));
        await restricted.addInitScript(() => {
            Storage.prototype.getItem = Storage.prototype.setItem = () => { throw new DOMException('Storage disabled', 'SecurityError'); };
        });
        await restricted.goto(`${url}/Settings`);
        await checkScheme(restricted, 'dark');
        await choose(restricted, '浅色');
        await checkScheme(restricted, 'light');
        await restricted.getByText('主题已切换，但浏览器未能保存设置。', { exact: true }).waitFor();
        assert.deepEqual(errors, []);
        console.log(JSON.stringify({ systemTheme: true, manualOverride: true, preferencesPersist: true, restrictedStorage: true, contrast, activeNav, selectedPopover, errors }, null, 2));
    } finally { await browser.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
