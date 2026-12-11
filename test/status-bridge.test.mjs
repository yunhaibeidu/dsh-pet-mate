import assert from 'node:assert/strict'
import test from 'node:test'

import { StatusBridge } from '../lib/status-bridge.js'

function setup() {
  const sent = []
  const helper = { ready: true, send: (message) => sent.push(message) }
  const listeners = new Map()
  const ctx = {
    on(name, listener) {
      listeners.set(name, listener)
    },
  }
  const bridge = new StatusBridge(helper)
  bridge.start(ctx)
  return { sent, listeners, helper }
}

function state(sent) {
  return sent.filter((message) => message.kind === 'state').at(-1)
}

test('maps turn and tool events to thinking/working', () => {
  const { sent, listeners } = setup()
  listeners.get('session/event')({ id: 's-1', header: { delegationDepth: 0 } }, { type: 'turn/start' })
  assert.deepEqual(state(sent), { v: 1, kind: 'state', state: 'thinking', text: '思考中…' })
  listeners.get('session/event')({ id: 's-1', header: { delegationDepth: 0 } }, { type: 'tool/call' })
  assert.equal(state(sent).state, 'working')
  assert.equal(state(sent).text, '工作中…')
})

test('maps visible assistant chunks to outputting', () => {
  const { sent, listeners } = setup()
  listeners.get('agent/assistant-stream')({
    agent: { session: { id: 's-1', header: { delegationDepth: 0 } } },
    frame: { type: 'chunk', chunk: { type: 'text-delta', text: 'hello' } },
  })
  assert.equal(state(sent).state, 'working')
  assert.equal(state(sent).text, '输出中…')
})

test('maps turn end to completed/error', () => {
  const { sent, listeners } = setup()
  listeners.get('session/event')({ id: 's-1' }, { type: 'turn/end', data: { reason: { kind: 'completed' } } })
  assert.equal(state(sent).text, '已完成')
  listeners.get('session/event')({ id: 's-1' }, { type: 'turn/end', data: { reason: { kind: 'error' } } })
  assert.equal(state(sent).state, 'error')
  assert.equal(state(sent).text, '发生错误')
})

test('ignores subagent sessions', () => {
  const { sent, listeners } = setup()
  listeners.get('session/event')({ id: 'sub', header: { delegationDepth: 1 } }, { type: 'turn/start' })
  assert.equal(sent.length, 0)
})
