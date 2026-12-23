// REQ-27 (KITS 7025): every Caseline page checked with axe and Google Lighthouse,
// both listed in KITS 7025 as approved accessibility tools.
//
// Walks the running app (docker compose) as a member of the public and as four
// demo staff accounts, signing in with MFA, and checks each page it reaches:
// public pages, sign-in and MFA, staff home, intake, the case page, cases list,
// account administration, the audit log, error and refusal pages, and forms
// showing their validation errors.
//
// Fails (exit code 1) on any axe or Lighthouse finding whose impact is serious
// or critical. Every finding, at every impact, is saved in reports/.
//
//   CASELINE_DEMO_PASSWORD=... node check.mjs     (CASELINE_URL defaults to https://localhost:8443)

import { createHmac } from 'node:crypto';
import { mkdir, mkdtemp, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { AxeBuilder } from '@axe-core/playwright';
import lighthouse from 'lighthouse';
import { chromium } from 'playwright';

const BASE_URL = process.env.CASELINE_URL ?? 'https://localhost:8443';
const PASSWORD = process.env.CASELINE_DEMO_PASSWORD;
const REPORTS = join(import.meta.dirname, 'reports');
const DEBUG_PORT = 9333;

// WCAG 2.0, 2.1 and 2.2 at levels A and AA, plus axe's best practices.
const AXE_TAGS = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa', 'best-practice'];
const FAILING_IMPACTS = new Set(['serious', 'critical']);

if (!PASSWORD) {
  console.error('Set CASELINE_DEMO_PASSWORD (the demo accounts\' password, from .env).');
  process.exit(2);
}

// --- Checking one page --------------------------------------------------------

const results = [];

// The status of the last page the browser loaded. When a page throws, the app's
// error handler shows the generic error page at the same URL with status 500,
// and that page would pass in place of the real one.
let lastPageStatus = null;
const ERROR_PAGE_HEADING = 'Something went wrong';

/**
 * Runs axe on the page as it is now. Runs Lighthouse too, unless the state
 * cannot be reached again by loading the URL (a form showing its errors after
 * a POST, for example): Lighthouse loads the URL itself in a new tab of the
 * same browser, so it is signed in as the same user.
 */
async function check(page, name, { lighthouse: runLighthouse = true } = {}) {
  const slug = name.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');
  const url = page.url();
  // A page that needs a sign-in the browser does not have redirects to the
  // sign-in page, and checking that page by mistake would hide the real one.
  if (new URL(url).pathname === '/Account/SignIn' && !name.startsWith('Sign in')) {
    throw new Error(`"${name}" was redirected to the sign-in page: ${url}`);
  }
  if (lastPageStatus >= 400) {
    throw new Error(`"${name}" answered with status ${lastPageStatus}: ${url}`);
  }
  if (name !== 'Error page' && (await page.locator('h1').first().textContent()) === ERROR_PAGE_HEADING) {
    throw new Error(`"${name}" shows the error page: ${url}`);
  }

  const axe = await new AxeBuilder({ page }).withTags(AXE_TAGS).analyze();
  await writeFile(join(REPORTS, `${slug}.axe.json`), JSON.stringify(axe, null, 2));
  const findings = axe.violations.map((v) => ({
    tool: 'axe', rule: v.id, impact: v.impact, help: v.help, count: v.nodes.length,
  }));

  let score = null;
  if (runLighthouse) {
    const run = await lighthouse(url, {
      port: DEBUG_PORT,
      output: ['html', 'json'],
      onlyCategories: ['accessibility'],
      onlyAudits: ['http-status-code'], // added to the category's audits: did Lighthouse get the page or an error?
      disableStorageReset: true, // keep the session cookie
      formFactor: 'desktop',
      screenEmulation: { disabled: true },
      throttlingMethod: 'provided',
      logLevel: 'error',
    });
    await writeFile(join(REPORTS, `${slug}.lighthouse.html`), run.report[0]);
    await writeFile(join(REPORTS, `${slug}.lighthouse.json`), run.report[1]);
    if (run.lhr.finalDisplayedUrl !== url) {
      throw new Error(`Lighthouse checked ${run.lhr.finalDisplayedUrl}, not ${url}: was its tab signed out?`);
    }
    // With an error status Lighthouse records a runtime error instead of running its audits.
    const status = run.lhr.audits['http-status-code'];
    if (run.lhr.runtimeError || status?.score !== 1) {
      throw new Error(`Lighthouse did not get the page at ${url}: `
        + `${run.lhr.runtimeError?.message ?? status?.displayValue ?? 'no status audit'}`);
    }
    const category = run.lhr.categories.accessibility;
    score = Math.round(category.score * 100);
    for (const ref of category.auditRefs) {
      const audit = run.lhr.audits[ref.id];
      if (ref.weight > 0 && audit.score === 0) {
        findings.push({
          tool: 'lighthouse', rule: ref.id, impact: audit.details?.debugData?.impact ?? 'unknown',
          help: audit.title, count: audit.details?.items?.length ?? 1,
        });
      }
    }
  }

  const failing = findings.filter((f) => FAILING_IMPACTS.has(f.impact));
  results.push({ name, path: new URL(url).pathname + new URL(url).search, score, findings, failing });
  console.log(`${failing.length ? 'FAIL' : 'ok  '} ${name}${score === null ? '' : ` (Lighthouse ${score})`}`
    + findings.map((f) => `\n       ${f.tool} ${f.impact}: ${f.rule} (${f.count})`).join(''));
}

// --- Signing in ---------------------------------------------------------------

/** The current 6-digit code for a base32 authenticator key (RFC 6238, as authenticator apps do). */
function totp(base32Key) {
  const alphabet = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567';
  let bits = '';
  for (const c of base32Key.replace(/[\s=]/g, '').toUpperCase()) {
    bits += alphabet.indexOf(c).toString(2).padStart(5, '0');
  }
  const key = Buffer.from(bits.match(/.{8}/g).map((b) => parseInt(b, 2)));
  const counter = Buffer.alloc(8);
  counter.writeBigUInt64BE(BigInt(Math.floor(Date.now() / 1000 / 30)));
  const hash = createHmac('sha1', key).update(counter).digest();
  const offset = hash[hash.length - 1] & 0x0f;
  return String((hash.readUInt32BE(offset) & 0x7fffffff) % 1_000_000).padStart(6, '0');
}

/** Signs in as a demo account. On its first sign-in the MFA page shows the setup key, which is read from the page. */
async function signIn(page, userName, { checkMfaPage = false } = {}) {
  await page.goto('/Account/SignIn');
  await page.fill('[name="Input.UserName"]', userName);
  await page.fill('[name="Input.Password"]', PASSWORD);
  await Promise.all([page.waitForURL('**/Account/Mfa'), page.click('main button[type=submit]')]);
  if (checkMfaPage) {
    await check(page, 'MFA enrolment');
  }
  const key = await page.locator('.setup-key').textContent();
  await page.fill('[name="Input.Code"]', totp(key));
  await Promise.all([page.waitForURL('**/Staff'), page.click('main button[type=submit]')]);
}

/** Signs out. The page answers the POST itself, with a "you are signed out" message. */
async function signOut(page, { checkPage = false } = {}) {
  await page.goto('/Account/SignOut');
  await Promise.all([
    page.waitForResponse((r) => r.request().method() === 'POST' && r.url().includes('/Account/SignOut')),
    page.click('main button[type=submit]'),
  ]);
  await page.waitForLoadState();
  if (checkPage) {
    await check(page, 'Signed out', { lighthouse: false });
  }
}

// --- The walk -----------------------------------------------------------------

await rm(REPORTS, { recursive: true, force: true });
await mkdir(REPORTS, { recursive: true });
const profile = await mkdtemp(join(tmpdir(), 'caseline-a11y-'));
const browser = await chromium.launchPersistentContext(profile, {
  baseURL: BASE_URL,
  ignoreHTTPSErrors: true, // the local certificate is self-signed
  args: [`--remote-debugging-port=${DEBUG_PORT}`, '--ignore-certificate-errors'],
});
const page = browser.pages()[0] ?? await browser.newPage();
page.on('response', (response) => {
  if (response.request().isNavigationRequest() && response.frame() === page.mainFrame()) {
    lastPageStatus = response.status();
  }
});

try {
  // A member of the public.
  await page.goto('/');
  await check(page, 'Home');
  await page.goto('/Privacy');
  await check(page, 'Privacy and security');
  await page.goto('/Accessibility');
  await check(page, 'Accessibility statement');
  await page.goto('/Complaints/File');
  await check(page, 'File a complaint');
  await page.click('main button[type=submit]');
  await page.waitForLoadState();
  await check(page, 'File a complaint, with errors', { lighthouse: false });

  await page.fill('[name="Input.ComplainantName"]', 'Alex Example');
  await page.fill('[name="Input.ContactEmail"]', 'alex@example.com');
  await page.fill('[name="Input.ContactPhone"]', '555-0100');
  await page.fill('[name="Input.SubjectName"]', 'Example Mutual Insurance');
  await page.selectOption('[name="Input.SubjectType"]', { index: 1 });
  await page.fill('[name="Input.Narrative"]', 'A synthetic complaint, filed by the accessibility check.');
  await Promise.all([page.waitForURL('**/Complaints/Submitted**'), page.click('main button[type=submit]')]);
  await check(page, 'Complaint received', { lighthouse: false });

  await page.goto('/Account/SignIn');
  await check(page, 'Sign in');
  await page.fill('[name="Input.UserName"]', 'nobody.demo');
  await page.fill('[name="Input.Password"]', 'Not-the-password-1');
  await page.click('main button[type=submit]');
  await page.waitForLoadState();
  await check(page, 'Sign in, failed', { lighthouse: false });
  await page.goto('/Error');
  await check(page, 'Error page');

  // Intake: staff home, the complaints queue, opening a case.
  await signIn(page, 'intake.demo', { checkMfaPage: true });
  await check(page, 'Staff home (intake)');
  await page.goto('/Intake');
  await check(page, 'Intake queue');
  await page.click('main a[href*="/Intake/Complaint"]');
  await page.waitForLoadState();
  await check(page, 'Open a case');
  await page.click('main button[type=submit]');
  await page.waitForLoadState();
  await check(page, 'Open a case, with errors', { lighthouse: false });
  await page.selectOption('[name="Category"]', { index: 1 });
  await Promise.all([page.waitForURL('**/Cases/Details**'), page.click('main button[type=submit]')]);
  const casePath = new URL(page.url()).pathname + new URL(page.url()).search;
  await check(page, 'Case (intake)');
  await page.selectOption('[name="Unit"]', { index: 1 });
  await Promise.all([page.waitForLoadState(), page.click('form[action*="handler=Route"] button[type=submit]')]);
  await page.goto('/Cases');
  await check(page, 'Cases list');
  await page.goto('/Admin/Users');
  await check(page, 'Access denied');
  await page.goto('/Account/SignOut');
  await check(page, 'Sign out');
  await signOut(page, { checkPage: true });

  // A supervisor sees the case with its assignment form, and assigns it.
  await signIn(page, 'supervisor.demo');
  await page.goto(casePath);
  await check(page, 'Case (supervisor)');
  await page.selectOption('[name="InvestigatorId"]', { label: 'Ivan Investigator (demo)' });
  await Promise.all([page.waitForLoadState(), page.click('form[action*="handler=Assign"] button[type=submit]')]);
  await signOut(page);

  // The investigator: only their own cases, and the case's working actions.
  await signIn(page, 'investigator.demo');
  await check(page, 'Staff home (investigator)');
  await page.goto('/Cases');
  await check(page, 'Cases list (investigator)');
  await page.goto(casePath);
  await check(page, 'Case (investigator, assigned)');
  await Promise.all([page.waitForLoadState(), page.click('form[action*="handler=StartReview"] button[type=submit]')]);
  await page.goto(casePath);
  await check(page, 'Case (investigator, in review)');
  await page.click('form[action*="handler=ProposeClosure"] button[type=submit]');
  await page.waitForLoadState();
  await check(page, 'Case (investigator), proposing closure with no disposition', { lighthouse: false });
  await signOut(page);

  // Account administration.
  await signIn(page, 'admin.demo');
  await check(page, 'Staff home (administrator)');
  await page.goto('/Admin/Users');
  await check(page, 'Accounts');
  await page.goto('/Admin/Users/Create');
  await check(page, 'Create an account');
  await page.click('main button[type=submit]');
  await page.waitForLoadState();
  await check(page, 'Create an account, with errors', { lighthouse: false });
  await signOut(page);

  // The audit log, searched for the case's records.
  await signIn(page, 'auditor.demo');
  await page.goto('/Audit');
  await check(page, 'Audit log');
  await page.goto('/Audit?Search.EventType=Case.Opened');
  await check(page, 'Audit log, search results');
  await signOut(page);
} finally {
  await browser.close();
  await rm(profile, { recursive: true, force: true });
}

// --- Summary ------------------------------------------------------------------

const failed = results.filter((r) => r.failing.length > 0);
const lines = [
  '## Accessibility checks (REQ-27)',
  '',
  `${results.length} page states checked with axe ${(await import('axe-core')).default.version} `
    + `(tags: ${AXE_TAGS.join(', ')}) and Lighthouse; fails on serious or critical findings.`,
  '',
  '| Page | Path | Lighthouse | Serious or critical | Other findings |',
  '|---|---|---|---|---|',
  ...results.map((r) => `| ${r.name} | \`${r.path}\` | ${r.score ?? 'n/a (after a form post)'} | `
    + `${r.failing.length ? r.failing.map((f) => `${f.tool}: ${f.rule}`).join(', ') : 'none'} | `
    + `${r.findings.filter((f) => !FAILING_IMPACTS.has(f.impact)).map((f) => `${f.tool}: ${f.rule} (${f.impact})`).join(', ') || 'none'} |`),
  '',
];
await writeFile(join(REPORTS, 'summary.md'), lines.join('\n'));
console.log(`\n${results.length} page states checked; ${failed.length} with serious or critical findings.`);
process.exit(failed.length ? 1 : 0);
