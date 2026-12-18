// Setup of the unit tests: lists draw all their rows at once (BaseList draws new rows over several
// frames in the browser), so tests see the whole list right after an update. The tests of the
// drawing over frames set a scheduler of their own.
import { afterEach, vi } from 'vitest'
import { disposePinia, type Pinia } from 'pinia'
import { setListFrameScheduler } from '@/components/base/listRendering'

setListFrameScheduler(null)

// Every Pinia a test creates (setActivePinia(createPinia()) or a plugin of mount) ends with the
// test: its stores stop, with their timers (e.g. the player publishes its state 300 ms after a
// change and every 10 seconds while it plays). A store action makes its Pinia the active one, so a
// timer of an earlier test that fired in a later one made the stores of that later test, and the
// components it mounts, use the Pinia of the earlier test.
const createdPinias = vi.hoisted((): Pinia[] => [])

vi.mock('pinia', async (importOriginal) => {
    const pinia = await importOriginal<typeof import('pinia')>()
    return {
        ...pinia,
        createPinia: (): Pinia => {
            const created = pinia.createPinia()
            createdPinias.push(created)
            return created
        },
    }
})

afterEach(() => {
    for (const pinia of createdPinias.splice(0)) {
        disposePinia(pinia)
    }
})
