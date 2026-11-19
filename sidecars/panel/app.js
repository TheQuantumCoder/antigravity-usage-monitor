// State
let dashboardData = null;
let currentGroupIndex = 0; // 0 = Gemini Models, 1 = 3rd party
let countdownInterval = null;
let autoSyncInterval = null;

const GAUGE_CIRCUMFERENCE = 2 * Math.PI * 40; // 251.327

// DOM elements
const activeModelNameEl = document.getElementById('active-model-name');
const modelProviderBadgeEl = document.getElementById('model-provider-badge');
const modelContextBadgeEl = document.getElementById('model-context-badge');
const modelModeBadgeEl = document.getElementById('model-mode-badge');

const tabGeminiBtn = document.getElementById('tab-gemini');
const tab3pBtn = document.getElementById('tab-3p');

const gaugeRing5h = document.getElementById('gauge-ring-5h');
const percent5hEl = document.getElementById('percent-5h');
const countdown5hEl = document.getElementById('countdown-5h');

const gaugeRingWeekly = document.getElementById('gauge-ring-weekly');
const percentWeeklyEl = document.getElementById('percent-weekly');
const countdownWeeklyEl = document.getElementById('countdown-weekly');

const userNameEl = document.getElementById('user-name');
const userPlanBadgeEl = document.getElementById('user-plan-badge');
const quotaDescTextEl = document.getElementById('quota-desc-text');
const refreshBtn = document.getElementById('refresh-btn');
const lastUpdatedTextEl = document.getElementById('last-updated-text');
const connStatusEl = document.getElementById('conn-status');

/**
 * Robust fetch wrapper that uses window.sidecar.fetch if available
 */
async function apiFetch(url, options = {}) {
  if (window.sidecar && typeof window.sidecar.fetch === 'function') {
    return window.sidecar.fetch(url, options);
  }
  return fetch(url, options);
}

/**
 * Format milliseconds into human-readable countdown
 */
function formatRemainingTime(ms) {
  if (ms == null || isNaN(ms)) return 'Not available';
  if (ms <= 0) return 'Refreshed!';

  const totalSeconds = Math.floor(ms / 1000);
  const days = Math.floor(totalSeconds / 86400);
  const hours = Math.floor((totalSeconds % 86400) / 3600);
  const minutes = Math.floor((totalSeconds % 3600) / 60);
  const seconds = totalSeconds % 60;

  if (days > 0) {
    return `${days}d ${hours}h ${minutes}m`;
  }
  if (hours > 0) {
    return `${hours}h ${minutes}m ${seconds}s`;
  }
  if (minutes > 0) {
    return `${minutes}m ${seconds}s`;
  }
  return `${seconds}s`;
}

/**
 * Choose gauge ring color based on percentage
 */
function getGaugeColor(fraction) {
  if (fraction > 0.5) return '#10b981'; // Green
  if (fraction > 0.2) return '#f59e0b'; // Amber
  return '#ef4444'; // Red
}

/**
 * Update the SVG radial gauge offset and color
 */
function setRadialGauge(ringEl, percentEl, fraction) {
  const safeFraction = Math.max(0, Math.min(1, fraction));
  const offset = GAUGE_CIRCUMFERENCE * (1 - safeFraction);

  ringEl.style.strokeDashoffset = offset.toFixed(2);
  ringEl.style.stroke = getGaugeColor(safeFraction);

  const displayPercent = (safeFraction * 100).toFixed(1) + '%';
  percentEl.textContent = displayPercent;
}

/**
 * Render the current state onto the dashboard UI
 */
function renderDashboard() {
  if (!dashboardData) return;

  // 1. Model Info
  const model = dashboardData.activeModel;
  if (model) {
    activeModelNameEl.textContent = model.displayName || model.id;
    modelProviderBadgeEl.textContent = model.provider === 'MODEL_PROVIDER_GOOGLE' ? 'Google' : 'Partner';

    const kTokens = Math.round((model.maxTokens || 32768) / 1024);
    modelContextBadgeEl.textContent = `Context: ${kTokens}K`;

    if (model.supportsThinking) {
      modelModeBadgeEl.textContent = 'Thinking';
      modelModeBadgeEl.className = 'badge badge-primary';
    } else {
      modelModeBadgeEl.textContent = 'Standard';
      modelModeBadgeEl.className = 'badge badge-subtle';
    }
  }

  // 2. User Info
  if (dashboardData.user) {
    userNameEl.textContent = dashboardData.user.name || dashboardData.user.email || 'Shivam Tiwari';
    userPlanBadgeEl.textContent = `${dashboardData.user.planName || 'Pro'} Tier`;
  }

  // 3. Quota Groups
  const groups = dashboardData.groups || [];
  const currentGroup = groups[currentGroupIndex] || groups[0];

  if (currentGroup) {
    const buckets = currentGroup.buckets || [];
    const b5h = buckets.find((b) => b.window === '5h' || b.bucketId.includes('5h'));
    const bWeekly = buckets.find((b) => b.window === 'weekly' || b.bucketId.includes('weekly'));

    // 5-Hour
    if (b5h) {
      setRadialGauge(gaugeRing5h, percent5hEl, b5h.remainingFraction);
    } else {
      setRadialGauge(gaugeRing5h, percent5hEl, 1.0);
    }

    // Weekly
    if (bWeekly) {
      setRadialGauge(gaugeRingWeekly, percentWeeklyEl, bWeekly.remainingFraction);
    } else {
      setRadialGauge(gaugeRingWeekly, percentWeeklyEl, 1.0);
    }
  }

  // Quota description
  if (dashboardData.quotaDescription) {
    quotaDescTextEl.textContent = dashboardData.quotaDescription;
  }

  // Connection status
  if (dashboardData.server?.connected) {
    connStatusEl.textContent = 'Live Connected';
    document.querySelector('.status-dot').style.backgroundColor = '#10b981';
  } else {
    connStatusEl.textContent = 'Reconnecting...';
    document.querySelector('.status-dot').style.backgroundColor = '#ef4444';
  }

  updateCountdowns();
}

/**
 * Live second-by-second countdown ticker
 */
function updateCountdowns() {
  if (!dashboardData) return;

  const now = Date.now();
  const groups = dashboardData.groups || [];
  const currentGroup = groups[currentGroupIndex] || groups[0];

  if (!currentGroup) return;

  const buckets = currentGroup.buckets || [];
  const b5h = buckets.find((b) => b.window === '5h' || b.bucketId.includes('5h'));
  const bWeekly = buckets.find((b) => b.window === 'weekly' || b.bucketId.includes('weekly'));

  if (b5h && b5h.resetTime) {
    const msLeft = new Date(b5h.resetTime).getTime() - now;
    countdown5hEl.textContent = formatRemainingTime(msLeft);
  } else {
    countdown5hEl.textContent = 'Full capacity';
  }

  if (bWeekly && bWeekly.resetTime) {
    const msLeft = new Date(bWeekly.resetTime).getTime() - now;
    countdownWeeklyEl.textContent = formatRemainingTime(msLeft);
  } else {
    countdownWeeklyEl.textContent = 'Full capacity';
  }
}

/**
 * Fetch fresh data from backend
 */
async function loadData(forceRefresh = false) {
  try {
    refreshBtn.classList.add('refreshing');
    const endpoint = forceRefresh ? '/api/refresh' : '/api/dashboard';
    const method = forceRefresh ? 'POST' : 'GET';

    const resp = await apiFetch(endpoint, { method });
    const data = await resp.json();

    if (data && !data.error) {
      dashboardData = data;
      renderDashboard();

      const timeStr = new Date().toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', second: '2-digit' });
      lastUpdatedTextEl.textContent = `Updated: ${timeStr}`;
    }
  } catch (err) {
    console.error('[Usage Monitor] Failed to load data:', err);
    connStatusEl.textContent = 'Offline / Retrying';
    document.querySelector('.status-dot').style.backgroundColor = '#f59e0b';
  } finally {
    refreshBtn.classList.remove('refreshing');
  }
}

// Event Listeners
tabGeminiBtn.addEventListener('click', () => {
  currentGroupIndex = 0;
  tabGeminiBtn.classList.add('active');
  tab3pBtn.classList.remove('active');
  renderDashboard();
});

tab3pBtn.addEventListener('click', () => {
  currentGroupIndex = 1;
  tab3pBtn.classList.add('active');
  tabGeminiBtn.classList.remove('active');
  renderDashboard();
});

refreshBtn.addEventListener('click', () => {
  loadData(true);
});

// Initialization
document.addEventListener('DOMContentLoaded', () => {
  loadData(false);

  // Tick countdowns every second
  countdownInterval = setInterval(updateCountdowns, 1000);

  // Auto-sync with server every 30 seconds
  autoSyncInterval = setInterval(() => {
    loadData(false);
  }, 30000);
});
