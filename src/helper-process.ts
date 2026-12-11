import { spawn, type ChildProcessWithoutNullStreams } from 'node:child_process'
import { EventEmitter } from 'node:events'
import { existsSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { createInterface } from 'node:readline'
import { fileURLToPath } from 'node:url'

import type { HelperMessage, HostMessage } from './protocol.js'

export type HelperLogger = {
  info?: (message: string) => void
  warn?: (message: string) => void
}

/** Owns the child process half of the JSON Lines bridge. */
export class HelperProcess extends EventEmitter {
  public ready = false
  private child?: ChildProcessWithoutNullStreams
  private disposed = false

  public constructor(private readonly logger?: HelperLogger) {
    super()
  }

  public start(): void {
    if (this.child !== undefined || this.disposed) return
    const launch = this.resolveLaunch()
    if (launch === undefined) {
      this.logger?.warn?.('dsh-pet-mate: helper executable not found')
      return
    }

    try {
      this.child = spawn(launch.command, launch.args, {
        stdio: ['pipe', 'pipe', 'pipe'],
        windowsHide: false,
      })
    } catch (error) {
      this.logger?.warn?.(`dsh-pet-mate: helper spawn failed: ${String(error)}`)
      return
    }

    const lines = createInterface({ input: this.child.stdout })
    lines.on('line', (line) => this.onLine(line))
    this.child.stderr.setEncoding('utf8')
    this.child.stderr.on('data', (chunk: string) => {
      this.logger?.warn?.(`dsh-pet-mate helper stderr: ${chunk.trim()}`)
    })
    this.child.on('error', (error) => {
      this.logger?.warn?.(`dsh-pet-mate: helper error: ${String(error)}`)
    })
    this.child.on('exit', () => {
      this.ready = false
      this.emit('closed')
    })
  }

  public send(message: HostMessage): void {
    if (this.child === undefined || this.child.stdin.destroyed) return
    try {
      this.child.stdin.write(`${JSON.stringify(message)}\n`)
    } catch {
      // A dead pipe is reported through the exit event.
    }
  }

  public dispose(): void {
    if (this.disposed) return
    this.disposed = true
    this.ready = false
    if (this.child === undefined) return
    try {
      this.send({ v: 1, kind: 'shutdown' })
      this.child.stdin.end()
    } catch {
      // Best effort.
    }
    const child = this.child
    setTimeout(() => {
      if (child.exitCode === null) child.kill()
    }, 1500).unref()
  }

  private onLine(line: string): void {
    if (line.trim().length === 0) return
    let message: HelperMessage
    try {
      message = JSON.parse(line) as HelperMessage
    } catch {
      return
    }
    if (message.v !== 1) return
    if (message.kind === 'ready') {
      this.ready = true
      this.emit('ready')
      return
    }
    this.emit('message', message)
  }

  private resolveLaunch(): { command: string; args: string[] } | undefined {
    const root = dirname(dirname(fileURLToPath(import.meta.url)))
    const explicit = process.env.DSH_PETMATE_HELPER
    if (explicit !== undefined && existsSync(explicit)) return launchFor(explicit)

    const runtimeExe = join(root, 'runtime', 'bin', 'win32-x64', 'DshPetMate.Desktop.exe')
    if (existsSync(runtimeExe)) return { command: runtimeExe, args: [] }

    // Development fallback: the apphost needs the .NET 10 runtime, so use the
    // SDK's dotnet executable with the DLL until a self-contained build exists.
    const devDll = join(root, 'desktop', 'bin', 'Release', 'net10.0-windows', 'DshPetMate.Desktop.dll')
    if (existsSync(devDll)) return launchFor(devDll)

    const devExe = join(root, 'desktop', 'bin', 'Release', 'net10.0-windows', 'DshPetMate.Desktop.exe')
    if (existsSync(devExe)) return { command: devExe, args: [] }

    return undefined
  }
}

function launchFor(file: string): { command: string; args: string[] } {
  if (file.toLowerCase().endsWith('.dll')) {
    return { command: process.env.DSH_PETMATE_DOTNET ?? 'dotnet', args: [file] }
  }
  return { command: file, args: [] }
}
