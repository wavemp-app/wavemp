// Setup of the unit tests: lists draw all their rows at once (BaseList draws new rows over several
// frames in the browser), so tests see the whole list right after an update. The tests of the
// drawing over frames set a scheduler of their own.
import { setListFrameScheduler } from '@/components/base/listRendering'

setListFrameScheduler(null)
