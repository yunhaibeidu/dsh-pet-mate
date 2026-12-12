import assert from 'node:assert/strict'
import test from 'node:test'

import { DialogueBridge } from '../lib/dialogue-bridge.js'

function setup(agent) {
  const sent = []
  const helper = { ready: true, send: (message) => sent.push(message) }
  const status = { lastSessionId: 's-1', onReply: () => () => {} }
  const ctx = { agents: { get: () => agent } }
  return { bridge: new DialogueBridge(helper, status, ctx), sent }
}

test('sends text to the last active session', async () => {
  let message
  const agent = {
    status: 'idle',
    followup: async (value) => { message = value },
  }
  const { bridge, sent } = setup(agent)
  await bridge.handle({ v: 1, kind: 'input', requestId: 1, text: 'hello' })
  assert.equal(message.content[0].text, 'hello')
  assert.equal(message.source.kind, 'user')
  assert.equal(sent.at(-1).kind, 'input-status')
  assert.equal(sent.at(-1).status, 'sent')
})

test('reports queued when the agent is running', async () => {
  const { bridge, sent } = setup({ status: 'running', followup: async () => {} })
  await bridge.handle({ v: 1, kind: 'input', requestId: 2, text: 'hi' })
  assert.equal(sent[0].status, 'queued')
})

test('fails closed without a session or agent', async () => {
  const noSession = new DialogueBridge(
    { ready: true, send: (message) => assert.equal(message.status, 'no-session') },
    { lastSessionId: undefined, onReply: () => () => {} },
    { agents: { get: () => undefined } },
  )
  await noSession.handle({ v: 1, kind: 'input', requestId: 3, text: 'hi' })

  const noAgent = new DialogueBridge(
    { ready: true, send: (message) => assert.equal(message.status, 'session-unavailable') },
    { lastSessionId: 's-1', onReply: () => () => {} },
    { agents: { get: () => undefined } },
  )
  await noAgent.handle({ v: 1, kind: 'input', requestId: 4, text: 'hi' })
})

test('reports rejected when followup throws', async () => {
  const sent = []
  const bridge = new DialogueBridge(
    { ready: true, send: (message) => sent.push(message) },
    { lastSessionId: 's-1', onReply: () => () => {} },
    { agents: { get: () => ({ status: 'idle', followup: async () => { throw new Error('no') } }) } },
  )
  await bridge.handle({ v: 1, kind: 'input', requestId: 5, text: 'hi' })
  assert.deepEqual(sent.map((message) => message.status), ['sent', 'rejected'])
})

test('cancels the running turn with the user cause', async () => {
  const calls = []
  const agent = {
    status: 'running',
    followup: async () => {},
    cancel: (cause) => calls.push(cause),
  }
  const { bridge, sent } = setup(agent)
  await bridge.handle({ v: 1, kind: 'input', requestId: 9, text: 'hello' })
  await bridge.handle({ v: 1, kind: 'cancel', requestId: 9 })
  assert.deepEqual(calls, [{ kind: 'user' }])
  assert.equal(sent.at(-1).kind, 'input-status')
  assert.equal(sent.at(-1).status, 'cancelled')
})

test('a cancel for a finished request does not touch the agent', async () => {
  const calls = []
  const agent = { status: 'idle', followup: async () => {}, cancel: (cause) => calls.push(cause) }
  const { bridge, sent } = setup(agent)
  await bridge.handle({ v: 1, kind: 'cancel', requestId: 42 })
  assert.deepEqual(calls, [])
  assert.equal(sent.at(-1).status, 'rejected')
})

