import { describe, expect, it } from 'vitest'
import { createPinia, defineStore, setActivePinia } from 'pinia'
import { onScopeDispose, ref } from 'vue'

// The setup of the unit tests (setup.ts) ends every Pinia with the test that created it, so the
// stores of a test stop with it, together with their timers.

const stopped = { count: 0 }

const useTickingStore = defineStore('ticking', () => {
    const ticks = ref(0)
    const timer = setInterval(() => ticks.value++, 1000)
    onScopeDispose(() => {
        clearInterval(timer)
        stopped.count++
    })
    return { ticks }
})

describe('Pinia of a test', () => {
    it('starts a store with a timer', () => {
        setActivePinia(createPinia())

        expect(useTickingStore().ticks).toBe(0)
        expect(stopped.count).toBe(0)
    })

    it('has stopped the store of the test before', () => {
        expect(stopped.count).toBe(1)
    })
})
