# CfgBox performance review

Release build on Windows, .NET 10. The selection measurement isolates the view model and excludes layout, disk access and snapshot creation.

| Finding | Priority | Verification |
| --- | --- | --- |
| Rebuilding the selected file list on each toggle | High | Median allocation fell from 66,032,040 to 120,040 bytes per 1,000 toggles. Median time fell from 83.73 to 0.48 ms. |
| Creating controls for offscreen files | High | WPF smoke test realized 13 of 4,096 backup rows and 10 of 201 dialog rows. Checked scrolling to the last row and filtering. |
| Repeated Steam library discovery | Medium | Library paths are cached per catalog. Icon discovery is separate. |

## Selection measurement

Load 4,096 1 KiB files in one group, select all, then execute the first row's toggle command 1,000 times. Start a Stopwatch after reading GC.GetAllocatedBytesForCurrentThread and read the allocation delta before accessing Selected. Repeat three times on the same list. Baseline commit fc4f41f.

| Run | Before (ms) | After (ms) | Before (bytes) | After (bytes) |
| --- | ---: | ---: | ---: | ---: |
| 1 | 105.08 | 0.50 | 66,032,040 | 120,040 |
| 2 | 83.73 | 0.48 | 66,032,040 | 120,040 |
| 3 | 72.26 | 0.43 | 66,043,536 | 120,040 |

These are local measurements. Container counts depend on window size and scaling. No end-to-end startup or transfer speedup was measured.
