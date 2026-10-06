'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const { createHandler } = require('./PlayerProgressLookup');
const context = { playerId: 'caller', projectId: 'project', environmentId: 'sandbox', serviceToken: 'server-token' };
const key = 'player_progress_candidate_v1_' + 'a'.repeat(32);
function fixture(change = {}) {
    const calls = [];
    let discovery = 0;
    const limits = { pages: 8, keys: 100, candidates: 16, envelopeBytes: 1024,
        readBytes: 10000, responseBytes: 4096, timeoutMs: 1000, ...change.limits };
    const handler = createHandler(async (url) => {
        calls.push(url);
        if (url.includes('/protected/')) return { results: change.denied ? [] : [{
            key: 'player.progress.qa.lookup', value: { enabled: true, projectId: 'project',
                environmentId: change.foreign ? 'foreign' : 'sandbox', limits } }] };
        if (url.includes('/keys')) {
            if (url.includes('?after=')) return { results: [{ key, writeLock: 'lock' }], links: {} };
            discovery++;
            if (change.empty) return { results: [], links: {} };
            if (change.page) return { results: [{ key: 'other', writeLock: 'x' }], links: { next: 'https://evil/' } };
            return { results: [{ key, writeLock: change.unstable && discovery > 1 ? 'changed' : 'lock' }], links: {} };
        }
        return { results: [{ key, writeLock: change.itemLock ? 'wrong' : 'lock', value: 'complete-envelope' }], links: {} };
    });
    return { calls, run: () => handler({ params: { playerId: 'source' }, context }) };
}
test('authorization is checked before any cross-player read', async () => {
    for (const change of [{ denied: true }, { foreign: true }]) {
        const f = fixture(change);
        await assert.rejects(f.run());
        assert.equal(f.calls.length, 1);
        assert.match(f.calls[0], /players\/caller\/protected\/items/);
    }
});
test('complete pagination only reads progress keys and confirms metadata', async () => {
    const f = fixture({ page: true });
    const result = await f.run();
    assert.equal(result.status, 'Observed');
    assert.equal(result.entries.length, 1);
    assert.equal(result.entries[0].payload, 'complete-envelope');
    assert.equal(f.calls.length, 6);
    assert.ok(f.calls.every(url => url.startsWith('https://cloud-save.services.api.unity.com/')));
    assert.ok(!f.calls.some(url => url.includes('items?keys=other')));
    assert.ok(!JSON.stringify(result).includes('server-token'));
});
test('empty is confirmed by a second traversal', async () => {
    const f = fixture({ empty: true });
    assert.deepEqual((await f.run()).entries, []);
    assert.equal(f.calls.length, 3);
});
test('unstable locks never return partial entries', async () => {
    for (const change of [{ unstable: true }, { itemLock: true }]) {
        const result = await fixture(change).run();
        assert.equal(result.status, 'Incomplete');
        assert.deepEqual(result.entries, []);
    }
});
test('server-owned pagination and byte budgets reject oversized observations', async () => {
    for (const limits of [{ pages: 1 }, { keys: 1 }, { envelopeBytes: 1 }, { readBytes: 1 }, { responseBytes: 1 }]) {
        const result = await fixture({ limits }).run();
        assert.notEqual(result.status, 'Observed');
        assert.deepEqual(result.entries, []);
    }
});
test('invalid IDs and missing trusted context do not issue reads', async () => {
    let reads = 0;
    const handler = createHandler(async () => { reads++; });
    await assert.rejects(handler({ params: { playerId: ' source ' }, context }));
    await assert.rejects(handler({ params: { playerId: 'source' }, context: { ...context, playerId: null } }));
    assert.equal(reads, 0);
});
test('provider failure does not expose credentials or partial observations', async () => {
    const handler = createHandler(async (url) => {
        if (url.includes('/protected/')) return { results: [{ key: 'player.progress.qa.lookup', value: {
            enabled: true, projectId: 'project', environmentId: 'sandbox', limits: {
                pages: 8, keys: 100, candidates: 16, envelopeBytes: 1024,
                readBytes: 10000, responseBytes: 4096, timeoutMs: 1000
            }
        } }] };
        throw new Error('server-token-private-payload');
    });
    const result = await handler({ params: { playerId: 'source' }, context });
    assert.equal(result.status, 'Incomplete');
    assert.deepEqual(result.entries, []);
    assert.ok(!JSON.stringify(result).includes('server-token'));
});
test('deadline is bounded across both discovery passes', async () => {
    let clock = 0;
    const handler = createHandler(async (url) => {
        if (url.includes('/protected/')) return { results: [{ key: 'player.progress.qa.lookup', value: {
            enabled: true, projectId: 'project', environmentId: 'sandbox', limits: {
                pages: 8, keys: 100, candidates: 16, envelopeBytes: 1024,
                readBytes: 10000, responseBytes: 4096, timeoutMs: 1
            }
        } }] };
        clock += 2;
        return { results: [], links: {} };
    }, () => clock);
    assert.equal((await handler({ params: { playerId: 'source' }, context })).status, 'Incomplete');
});

test('server policy cannot exceed documented Cloud Code response or execution limits', async () => {
    for (const limits of [{ responseBytes: 2 * 1024 * 1024 + 1 }, { timeoutMs: 15001 }]) {
        const f = fixture({ limits });
        await assert.rejects(f.run(), /service limits/);
        assert.equal(f.calls.length, 1);
    }
});
