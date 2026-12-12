import assert from 'node:assert/strict'
import test from 'node:test'

import { ApprovalBridge } from '../lib/approval-bridge.js'

function makeHelper(ready = true) {
  return {
    ready,
    sent: [],
    send(message) { this.sent.push(message) },
  }
}

function request(overrides = {}) {
  return { agent: { session: { id: 's-1' } }, tool: 'pwsh', ...overrides }
}

test('claims one approval for a ready helper and resolves allowed-once', async () => {
  const helper = makeHelper()
  const bridge = new ApprovalBridge(helper)
  let delegated = false
  const promise = bridge.request(request(), async () => { delegated = true; return 'allowed-once' })

  assert.equal(delegated, false)
  const sent = helper.sent.find((message) => message.kind === 'approval-request')
  assert.equal(sent.action, '运行命令')

  bridge.answer({ v: 1, kind: 'approval-answer', requestId: sent.requestId, outcome: 'allowed-once' })
  assert.equal(await promise, 'allowed-once')
  assert.ok(helper.sent.some((message) => message.kind === 'approval-resolved' && message.outcome === 'allowed-once'))
})

test('delegates when the helper is not ready', async () => {
  const bridge = new ApprovalBridge(makeHelper(false))
  const outcome = await bridge.request(request(), async () => 'rejected')
  assert.equal(outcome, 'rejected')
})

test('forwards a bounded local detail from displayReason', async () => {
  const helper = makeHelper()
  const bridge = new ApprovalBridge(helper)
  const promise = bridge.request(
    request({ displayReason: { en: 'Run tests', 'zh-CN': '运行测试' } }),
    async () => 'allowed-once',
  )
  const sent = helper.sent.find((message) => message.kind === 'approval-request')
  assert.equal(sent.detail, '运行测试')
  bridge.answer({ v: 1, kind: 'approval-answer', requestId: sent.requestId, outcome: 'allowed-once' })
  await promise
})

test('fails closed when the helper closes with a pending approval', async () => {
  const helper = makeHelper()
  const bridge = new ApprovalBridge(helper)
  const promise = bridge.request(request(), async () => 'allowed-once')
  bridge.helperClosed()
  assert.equal(await promise, 'unavailable')
})

test('claims up to three approvals, queues them, and delegates the rest', async () => {
  const helper = makeHelper()
  const bridge = new ApprovalBridge(helper)
  const first = bridge.request(request(), async () => 'allowed-once')
  const second = bridge.request(request({ agent: { session: { id: 's-2' } } }), async () => 'rejected')
  const third = bridge.request(request(), async () => 'allowed-once')

  const cards = helper.sent.filter((message) => message.kind === 'approval-request')
  assert.equal(cards.length, 3)
  assert.deepEqual(cards.map((card) => card.pending), [1, 2, 3])

  let delegated = false
  const fourth = bridge.request(request(), async () => {
    delegated = true
    return 'rejected'
  })
  assert.equal(await fourth, 'rejected')
  assert.equal(delegated, true)

  bridge.answer({ v: 1, kind: 'approval-answer', requestId: cards[0].requestId, outcome: 'allowed-once' })
  assert.equal(await first, 'allowed-once')
  const resolved = helper.sent.filter((message) => message.kind === 'approval-resolved')
  assert.equal(resolved.at(-1).remaining, 2)

  bridge.answer({ v: 1, kind: 'approval-answer', requestId: cards[1].requestId, outcome: 'rejected' })
  assert.equal(await second, 'rejected')
  bridge.answer({ v: 1, kind: 'approval-answer', requestId: cards[2].requestId, outcome: 'allowed-once' })
  assert.equal(await third, 'allowed-once')

  const states = helper.sent.filter((message) => message.kind === 'state')
  assert.equal(states.at(-1).text, '已处理')
})

test('shows the queue depth in the waiting status', async () => {
  const helper = makeHelper()
  const bridge = new ApprovalBridge(helper)
  void bridge.request(request(), async () => 'allowed-once')
  void bridge.request(request({ agent: { session: { id: 's-2' } } }), async () => 'rejected')

  const waiting = helper.sent.filter((message) => message.kind === 'state' && message.state === 'waiting')
  assert.equal(waiting.at(-1).text, '等待审批（2 个）')
  // The card itself still names the action.
  const cards = helper.sent.filter((message) => message.kind === 'approval-request')
  assert.equal(cards.length, 2)
  assert.ok(cards.every((card) => card.action.length > 0))
})

test('labels the approval with the session title when known', async () => {
  const helper = makeHelper()
  const bridge = new ApprovalBridge(helper, (sessionId) => (sessionId === 's-1' ? '会话A' : undefined))
  const promise = bridge.request(request(), async () => 'allowed-once')
  const card = helper.sent.find((message) => message.kind === 'approval-request')
  assert.equal(card.session, '会话A')
  bridge.answer({ v: 1, kind: 'approval-answer', requestId: card.requestId, outcome: 'allowed-once' })
  await promise
})

test('withdraws an aborted approval and resolves cancelled', async () => {
  const helper = makeHelper()
  const bridge = new ApprovalBridge(helper)
  const controller = new AbortController()
  const promise = bridge.request(request({ signal: controller.signal }), async () => 'allowed-once')
  controller.abort()
  assert.equal(await promise, 'cancelled')
})
