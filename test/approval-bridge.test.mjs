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

test('delegates a concurrent second approval so one card cannot orphan another', async () => {
  const helper = makeHelper()
  const bridge = new ApprovalBridge(helper)
  void bridge.request(request(), async () => 'allowed-once')
  const outcome = await bridge.request(request({ agent: { session: { id: 's-2' } } }), async () => 'rejected')
  assert.equal(outcome, 'rejected')
})

test('withdraws an aborted approval and resolves cancelled', async () => {
  const helper = makeHelper()
  const bridge = new ApprovalBridge(helper)
  const controller = new AbortController()
  const promise = bridge.request(request({ signal: controller.signal }), async () => 'allowed-once')
  controller.abort()
  assert.equal(await promise, 'cancelled')
})
