'use strict';
const PolicyKey = 'player.progress.qa.lookup';
const CandidatePrefix = 'player_progress_candidate_v1_';
const CandidatePattern = /^player_progress_candidate_v1_[a-f0-9]{32}$/;
const PolicyTimeoutMilliseconds = 5000;
const MaximumPolicyResponseBytes = 65536;
const MaximumScriptResponseBytes = 2 * 1024 * 1024;
const MaximumScriptExecutionMilliseconds = 15000;
const ServiceHost = 'https://cloud-save.services.api.unity.com';
function requireText(value, maximum = 512) {
    if (typeof value !== 'string' || !value.length || value !== value.trim() || value.length > maximum) {
        throw new Error('Invalid lookup identity.');
    }
    return value;
}
function createHandler(get, now = () => Date.now()) {
    return async ({ params, context }) => {
        const playerId = requireText(params && params.playerId);
        const caller = requireText(context && context.playerId);
        const projectId = requireText(context.projectId);
        const environmentId = requireText(context.environmentId);
        requireText(context.serviceToken, 16384);
        const base = `${ServiceHost}/v1/data/projects/${encodeURIComponent(projectId)}/players/`;
        const started = now();
        const initial = await get(`${base}${encodeURIComponent(caller)}/protected/items?keys=${PolicyKey}`, context);
        if (!initial || !Array.isArray(initial.results) || initial.results.length !== 1 ||
            initial.results[0].key !== PolicyKey || initial.links?.next) {
            throw new Error('QA caller is not authorized.');
        }
        const policy = initial.results[0].value;
        if (!policy || policy.enabled !== true || policy.projectId !== projectId ||
            policy.environmentId !== environmentId) {
            throw new Error('QA caller is not authorized.');
        }
        const limits = policy.limits;
        for (const name of ['pages', 'keys', 'candidates', 'envelopeBytes', 'readBytes', 'responseBytes', 'timeoutMs']) {
            if (!limits || !Number.isSafeInteger(limits[name]) || limits[name] <= 0) {
                throw new Error('QA server capacity policy is invalid.');
            }
        }
        if (limits.responseBytes > MaximumScriptResponseBytes ||
            limits.timeoutMs > MaximumScriptExecutionMilliseconds) {
            throw new Error('QA policy exceeds Cloud Code service limits.');
        }
        if (limits.candidates > 16) {
            throw new Error('QA candidate policy exceeds the protocol.');
        }
        let pages = 0, keys = 0, bytes = 0;
        const source = `${base}${encodeURIComponent(playerId)}/`;
        const result = (status, entries = []) => ({ version: 1, projectId, environmentId, playerId, status, entries });
        const check = () => {
            if (now() - started >= limits.timeoutMs) throw new Error('Lookup deadline exceeded.');
        };
        const read = async (url) => {
            check();
            const remaining = limits.timeoutMs - (now() - started);
            const response = await get(url, context, { ...limits, timeoutMs: remaining });
            check();
            const size = Buffer.byteLength(JSON.stringify(response), 'utf8');
            bytes += size;
            if (size > limits.responseBytes || bytes > limits.readBytes) throw new Error('Lookup capacity exceeded.');
            return response;
        };
        const discover = async () => {
            const seen = new Set(), candidates = new Map();
            let after = null;
            do {
                if (++pages > limits.pages) throw new Error('Lookup page capacity exceeded.');
                const response = await read(`${source}keys${after ? `?after=${encodeURIComponent(after)}` : ''}`);
                if (!Array.isArray(response.results) || response.results.length > 100 ||
                    (response.links?.next && response.results.length === 0)) throw new Error('Invalid key page.');
                for (const entry of response.results) {
                    const key = requireText(entry.key, 255);
                    if (seen.has(key) || (after && key <= after) || ++keys > limits.keys) {
                        throw new Error('Incomplete or oversized key observation.');
                    }
                    seen.add(key);
                    after = key;
                    if (key.startsWith(CandidatePrefix)) {
                        if (!CandidatePattern.test(key)) throw new Error('Invalid candidate key.');
                        candidates.set(key, requireText(entry.writeLock, 256));
                        if (candidates.size > limits.candidates) throw new Error('Candidate capacity exceeded.');
                    }
                }
                if (!response.links?.next) return candidates;
                // Do not follow untrusted absolute pagination URLs.
            } while (true);
        };
        try {
            const observed = await discover(), entries = [];
            for (const [key, writeLock] of observed) {
                const response = await read(`${source}items?keys=${encodeURIComponent(key)}`);
                if (!Array.isArray(response.results) || response.results.length !== 1 || response.links?.next) {
                    return result('Incomplete');
                }
                const item = response.results[0];
                if (item.key !== key || item.writeLock !== writeLock || typeof item.value !== 'string') {
                    return result('Incomplete');
                }
                if (Buffer.byteLength(item.value, 'utf8') > limits.envelopeBytes) return result('LimitExceeded');
                entries.push({ key, writeLock, payload: item.value });
            }
            const confirmed = await discover();
            if (observed.size !== confirmed.size || [...observed].some(([key, lock]) => confirmed.get(key) !== lock)) {
                return result('Incomplete');
            }
            const complete = result('Observed', entries);
            if (Buffer.byteLength(JSON.stringify({ output: complete }), 'utf8') > limits.responseBytes) {
                return result('LimitExceeded');
            }
            return complete;
        } catch (_) {
            return result('Incomplete');
        }
    };
}
module.exports = async (input) => {
    const axios = require('axios-0.21');
    try {
        return await createHandler(async (url, context, limits) => {
            const response = await axios.get(url, {
                headers: { Authorization: `Bearer ${context.serviceToken}`, Accept: 'application/json' },
                timeout: limits ? limits.timeoutMs : PolicyTimeoutMilliseconds,
                maxContentLength: limits ? limits.responseBytes : MaximumPolicyResponseBytes,
                maxRedirects: 0
            });
            return response.data;
        })(input);
    } catch (_) {
        // Cloud Code may log rejected invocations. Never forward an HTTP exception with service credentials.
        throw new Error('QA lookup is unavailable or the caller is not authorized.');
    }
};
module.exports.params = { playerId: { type: 'String', required: true } };
module.exports.createHandler = createHandler;
