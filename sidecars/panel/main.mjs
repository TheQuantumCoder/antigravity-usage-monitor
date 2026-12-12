import { readFileSync, existsSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import os from 'node:os';
import http from 'node:http';

const here = dirname(fileURLToPath(import.meta.url));

// Resolve Sidecar SDK (supports both Antigravity loader and fallback paths)
let SidecarApp, Response;
try {
  const sdk = await import('sidecar_sdk');
  SidecarApp = sdk.SidecarApp;
  Response = sdk.Response;
} catch (e) {
  const possiblePaths = [
    join(os.homedir(), '.gemini', 'antigravity', 'lib', 'node_modules', 'sidecar_sdk', 'index.mjs'),
    join(os.homedir(), '.gemini', 'config', 'node_modules', 'sidecar_sdk', 'index.mjs'),
  ];
  let loaded = false;
  for (const p of possiblePaths) {
    if (existsSync(p)) {
      const fileUrl = new URL(`file:///${p.replace(/\\/g, '/')}`).href;
      const sdk = await import(fileUrl);
      SidecarApp = sdk.SidecarApp;
      Response = sdk.Response;
      loaded = true;
      break;
    }
  }
  if (!loaded) {
    throw new Error('Could not locate sidecar_sdk in system or ~/.gemini');
  }
}

const app = new SidecarApp();

const LS_ADDRESS = process.env.ANTIGRAVITY_LS_ADDRESS || 'localhost:63285';
const CSRF_TOKEN = process.env.ANTIGRAVITY_CSRF_TOKEN || '';
const APP_DATA_DIR = process.env.ANTIGRAVITY_APP_DATA_DIR || join(os.homedir(), '.gemini', 'antigravity');

// In-memory cache
let cachedDashboard = null;
let lastFetchTime = 0;
const CACHE_TTL_MS = 2000; // 2 seconds cache for responsiveness

/**
 * Perform an RPC call to the Antigravity Language Server
 */
function callLanguageServer(method, payload = {}) {
  return new Promise((resolve) => {
    try {
      const [host, portStr] = LS_ADDRESS.split(':');
      const port = parseInt(portStr, 10);
      const postData = JSON.stringify(payload);

      const req = http.request(
        {
          hostname: host,
          port: port,
          path: `/exa.language_server_pb.LanguageServerService/${method}`,
          method: 'POST',
          headers: {
            'Content-Type': 'application/json',
            'Content-Length': Buffer.byteLength(postData),
            'x-codeium-csrf-token': CSRF_TOKEN,
          },
          timeout: 4000,
        },
        (res) => {
          let data = '';
          res.on('data', (chunk) => {
            data += chunk;
          });
          res.on('end', () => {
            try {
              if (res.statusCode >= 200 && res.statusCode < 300) {
                const parsed = JSON.parse(data);
                resolve({ success: true, data: parsed });
              } else {
                resolve({ success: false, status: res.statusCode, error: data });
              }
            } catch (err) {
              resolve({ success: false, error: err.message, raw: data });
            }
          });
        }
      );

      req.on('error', (err) => {
        resolve({ success: false, error: err.message });
      });

      req.on('timeout', () => {
        req.destroy();
        resolve({ success: false, error: 'Request timeout' });
      });

      req.write(postData);
      req.end();
    } catch (e) {
      resolve({ success: false, error: e.message });
    }
  });
}

/**
 * Read the active agent model from antigravity_state.pbtxt
 */
function getActiveModelTag() {
  try {
    const statePath = join(APP_DATA_DIR, 'antigravity_state.pbtxt');
    if (existsSync(statePath)) {
      const content = readFileSync(statePath, 'utf8');
      const match = content.match(/last_selected_agent_model:\s*([A-Za-z0-9_]+)/);
      if (match && match[1]) {
        return match[1].trim();
      }
    }
  } catch (err) {
    console.error('[sidecar] Error reading antigravity_state.pbtxt:', err.message);
  }
  return null;
}

/**
 * Aggregate all real-time model and quota information
 */
async function getDashboardData(forceRefresh = false) {
  const now = Date.now();
  if (!forceRefresh && cachedDashboard && (now - lastFetchTime < CACHE_TTL_MS)) {
    return cachedDashboard;
  }

  // 1. Fetch live quotas, models, and user status concurrently
  const [quotaRes, modelsRes, userRes] = await Promise.all([
    callLanguageServer('RetrieveUserQuotaSummary', {}),
    callLanguageServer('GetAvailableModels', {}),
    callLanguageServer('GetUserStatus', {}),
  ]);

  // 2. Parse Quota
  let quotaGroups = [];
  let quotaDescription = '';
  if (quotaRes.success && quotaRes.data?.response) {
    quotaGroups = quotaRes.data.response.groups || [];
    quotaDescription = quotaRes.data.response.description || '';
  }

  // Normalize quota buckets with friendly remaining % and reset countdown ms
  const processedGroups = quotaGroups.map((group) => {
    const buckets = (group.buckets || []).map((bucket) => {
      const remainingFraction = typeof bucket.remainingFraction === 'number' ? bucket.remainingFraction : 1.0;
      const remainingPercent = Math.round(remainingFraction * 1000) / 10; // e.g. 96.8%
      const resetTime = bucket.resetTime ? new Date(bucket.resetTime).getTime() : null;
      const msUntilReset = resetTime ? Math.max(0, resetTime - now) : null;

      return {
        bucketId: bucket.bucketId || '',
        displayName: bucket.displayName || '',
        description: bucket.description || '',
        window: bucket.window || '', // '5h' or 'weekly'
        remainingFraction,
        remainingPercent,
        resetTime: bucket.resetTime || null,
        msUntilReset,
      };
    });

    return {
      displayName: group.displayName || '',
      description: group.description || '',
      buckets,
    };
  });

  // 3. Parse Models & identify active model
  const rawModels = modelsRes.success && modelsRes.data?.response?.models ? modelsRes.data.response.models : {};
  const activeModelTag = getActiveModelTag();

  let activeModelInfo = null;
  const availableModelsList = [];

  for (const [key, modelData] of Object.entries(rawModels)) {
    const displayName = modelData.displayName || key;
    const modelTag = modelData.model || '';
    const item = {
      id: key,
      displayName,
      modelTag,
      maxTokens: modelData.maxTokens || 0,
      supportsThinking: Boolean(modelData.supportsThinking),
      thinkingBudget: modelData.thinkingBudget || 0,
      provider: modelData.modelProvider || 'MODEL_PROVIDER_GOOGLE',
      recommended: Boolean(modelData.recommended),
    };

    availableModelsList.push(item);

    if (activeModelTag && (modelTag === activeModelTag || key === activeModelTag)) {
      activeModelInfo = item;
    }
  }

  // Fallback if not matched
  if (!activeModelInfo) {
    if (activeModelTag) {
      activeModelInfo = {
        id: activeModelTag,
        displayName: activeModelTag.replace('MODEL_PLACEHOLDER_', 'Model ').replace('MODEL_', ''),
        modelTag: activeModelTag,
        maxTokens: 32768,
        supportsThinking: false,
        provider: 'MODEL_PROVIDER_GOOGLE',
      };
    } else {
      activeModelInfo = {
        id: 'gemini-3.8-flash-medium',
        displayName: 'Gemini 3.8 Flash (Medium)',
        modelTag: 'MODEL_PLACEHOLDER_M319',
        maxTokens: 32768,
        supportsThinking: false,
        provider: 'MODEL_PROVIDER_GOOGLE',
      };
    }
  }

  // 4. Parse User Status
  const userInfo = userRes.success && userRes.data?.userStatus ? userRes.data.userStatus : null;
  const planInfo = userInfo?.planStatus?.planInfo || null;

  const user = {
    name: userInfo?.name || 'User',
    email: userInfo?.email || '',
    planName: planInfo?.planName || 'Pro',
    teamsTier: planInfo?.teamsTier || 'TEAMS_TIER_PRO',
    promptCredits: planInfo?.monthlyPromptCredits || 0,
    flowCredits: planInfo?.monthlyFlowCredits || 0,
  };

  const payload = {
    activeModel: activeModelInfo,
    activeModelTag,
    groups: processedGroups,
    quotaDescription,
    user,
    availableModelsCount: availableModelsList.length,
    server: {
      connected: quotaRes.success || modelsRes.success,
      lsAddress: LS_ADDRESS,
      lastSync: new Date().toISOString(),
    },
  };

  cachedDashboard = payload;
  lastFetchTime = now;
  return payload;
}

// Routes
app.page('/', () => readFileSync(join(here, 'index.html'), 'utf8'));
app.page('/app.js', () => readFileSync(join(here, 'app.js'), 'utf8'));

app.api(
  '/styles.css',
  () => new Response(readFileSync(join(here, 'styles.css'), 'utf8'), { contentType: 'text/css' }),
  'GET'
);

app.api(
  '/logo.svg',
  () => new Response(readFileSync(join(here, '..', '..', 'assets', 'logo.svg'), 'utf8'), { contentType: 'image/svg+xml' }),
  'GET'
);

app.api(
  '/favicon.ico',
  () => new Response(readFileSync(join(here, '..', '..', 'assets', 'logo.ico')), { contentType: 'image/x-icon' }),
  'GET'
);

app.api('/api/dashboard', async () => {
  return await getDashboardData(false);
}, 'GET');

app.api('/api/refresh', async () => {
  return await getDashboardData(true);
}, 'POST');

app.run();
console.log('[antigravity-usage-monitor] Sidecar service running successfully.');

// Local loopback bridge for the standalone Windows desktop widget
const WIDGET_PORT = Number(process.env.USAGE_WIDGET_PORT) || 47821;
const widgetServer = http.createServer(async (req, res) => {
  res.setHeader('Content-Type', 'application/json');
  try {
    if (req.url === '/api/refresh' && req.method === 'POST') {
      res.end(JSON.stringify(await getDashboardData(true)));
    } else if (req.url === '/api/dashboard' && req.method === 'GET') {
      res.end(JSON.stringify(await getDashboardData(false)));
    } else {
      res.statusCode = 404;
      res.end(JSON.stringify({ error: 'Not found' }));
    }
  } catch (err) {
    res.statusCode = 500;
    res.end(JSON.stringify({ error: err.message }));
  }
});
widgetServer.on('error', (err) => {
  console.error('[antigravity-usage-monitor] Widget bridge error:', err.message);
});
widgetServer.listen(WIDGET_PORT, '127.0.0.1');
