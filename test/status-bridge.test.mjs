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
  return { sent, listeners, helper, bridge }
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
  assert.equal(state(sent).text, '回复中…')
})

test('maps turn end to completed/error', () => {
  const { sent, listeners } = setup()
  listeners.get('session/event')({ id: 's-1' }, { type: 'turn/end', data: { reason: { kind: 'completed' } } })
  assert.equal(state(sent).text, '已完成')
  listeners.get('session/event')({ id: 's-1' }, { type: 'turn/end', data: { reason: { kind: 'error' } } })
  assert.equal(state(sent).state, 'error')
  assert.equal(state(sent).text, '发生错误')
})

test('turn end carries a one-shot notification event', () => {
  const { sent, listeners } = setup()
  listeners.get('session/event')({ id: 's-1' }, { type: 'turn/end', data: { reason: { kind: 'completed' } } })
  assert.equal(state(sent).event, 'completed')
  assert.equal(state(sent).session, 's-1')
  listeners.get('session/event')({ id: 's-1' }, { type: 'turn/end', data: { reason: { kind: 'error' } } })
  assert.equal(state(sent).event, 'error')
})

test('repeated completions are not swallowed by the status dedupe', () => {
  const { sent, listeners } = setup()
  const turnEnd = { type: 'turn/end', data: { reason: { kind: 'completed' } } }
  listeners.get('session/event')({ id: 's-1' }, turnEnd)
  listeners.get('session/event')({ id: 's-1' }, turnEnd)
  const events = sent.filter((message) => message.kind === 'state' && message.event === 'completed')
  assert.equal(events.length, 2)
})

test('a disposed session marks the pet disconnected', () => {
  const { sent, listeners } = setup()
  listeners.get('session/event')({ id: 's-1' }, { type: 'turn/start' })
  listeners.get('session/disposed')({ id: 's-1' })
  assert.equal(state(sent).text, '会话已关闭')
  assert.equal(state(sent).event, 'session-closed')
})

test('ignores subagent sessions', () => {
  const { sent, listeners } = setup()
  listeners.get('session/event')({ id: 'sub', header: { delegationDepth: 1 } }, { type: 'turn/start' })
  assert.equal(sent.length, 0)
})

test('follows only the pinned session', () => {
  const { sent, listeners, bridge } = setup()
  bridge.setPinnedSession('s-2')
  listeners.get('session/event')({ id: 's-1' }, { type: 'turn/start' })
  assert.equal(sent.length, 0)
  listeners.get('session/event')({ id: 's-2' }, { type: 'turn/start' })
  assert.equal(state(sent).text, '思考中…')
})

test('follows the latest session again after unpinning', () => {
  const { sent, listeners, bridge } = setup()
  bridge.setPinnedSession('s-2')
  listeners.get('session/event')({ id: 's-1' }, { type: 'turn/start' })
  assert.equal(sent.length, 0)
  bridge.setPinnedSession(undefined)
  listeners.get('session/event')({ id: 's-1' }, { type: 'turn/start' })
  assert.equal(state(sent).text, '思考中…')
})

test('a pinned session closing marks the pet disconnected', () => {
  const { sent, listeners, bridge } = setup()
  bridge.setPinnedSession('s-2')
  listeners.get('session/event')({ id: 's-2' }, { type: 'turn/start' })
  listeners.get('session/disposed')({ id: 's-1' })
  assert.notEqual(state(sent).text, '会话已关闭')
  listeners.get('session/disposed')({ id: 's-2' })
  assert.equal(state(sent).text, '会话已关闭')
})

test('maps ask_user_question to question state', () => {
  const { sent, listeners } = setup()
  listeners.get('session/event')({ id: 's-1', header: { delegationDepth: 0 } }, { type: 'tool/call', data: { name: 'ask_user_question', arguments: JSON.stringify({ questions: [{ id: 'q1', question: '选哪个？', options: [{ label: 'A' }, { label: 'B' }] }] }) } })
  assert.equal(state(sent).state, 'question')
  assert.equal(state(sent).text, '等待你的回答')
  const question = sent.find((message) => message.kind === 'question')
  assert.equal(question.text, '选哪个？')
  assert.deepEqual(question.options.map((option) => option.label), ['A', 'B'])
  listeners.get('session/event')({ id: 's-1', header: { delegationDepth: 0 } }, { type: 'tool/call', data: { name: 'read_file' } })
  assert.equal(state(sent).state, 'working')
  assert.equal(state(sent).text, '工作中…')
})
