<script setup lang="ts">
import SliderWithNumber from './components/templates/SliderWithNumber.vue'
import { pagtabokLabels, pagtabokLabelsId, pagtabokLabelsIdIm } from './scripts/pagtabok.ts'
import type { PagtabokContext } from './scripts/pagtabok.ts'
import type { FractalContext, TabId } from './scripts/mainTab.ts'
import { tabs } from './scripts/mainTab.ts'
import { ref, reactive } from 'vue'

// Tab header
const activeTabMain = ref<TabId>('zc')

// Contexts
const fractalCtx = reactive<FractalContext>({
  zc: {
    z: { re: 0, im: 0 },
    c: { re: 0.24, im: 0.56 }
  },
  coeff: {
    alpha: { re: 1, im: 0 },
    beta: { re: 1, im: 0 },
    gamma: { re: 1, im: 0 },
  },
  exponent: {
    z: { re: 2, im: 0 },
    c: { re: 1, im: 0 },
  },
  bailout: {
    bailoutSqr: 256,
    escCriteriaCoeff: 1
  },
  view: {
    offsetX: -0.75,
    offsetY: 0,
    zoom: 0,
    maxIterations: 100,
    gammaCorrection: 1
  },
})

const pagtabokCtx = reactive<PagtabokContext>({
  Z: { re: 0, im: 0 },
  C: { re: 1, im: 1 },
  Alpha: { re: 0, im: 0 },
  Beta: { re: 0, im: 0 },
  Gamma: { re: 0, im: 0 },
  'Z Exponent': { re: 0, im: 0 },
  'C Exponent': { re: 0, im: 0 },
})

</script>

<template>
  <main>
    <section class="main-pane">
      <div class="tab-header">
        <button v-for="tab in tabs" :key="tab.id" type="button" role="tab" @click="activeTabMain = tab.id">
          {{ tab.label }}
        </button>
      </div>

      <div class="tab-content">
        <section id="zc" v-show="activeTabMain === 'zc'" role="tabpanel">
          <SliderWithNumber label="Z RE" />
          <SliderWithNumber label="Z IM" />
          <SliderWithNumber label="C RE" />
          <SliderWithNumber label="C IM" />
        </section>

        <section id="coeff" v-show="activeTabMain === 'coeff'" role="tabpanel">
          <SliderWithNumber label="Alpha RE" />
          <SliderWithNumber label="Alpha IM" />
          <SliderWithNumber label="Beta RE" />
          <SliderWithNumber label="Beta IM" />
          <SliderWithNumber label="Gamma RE" />
          <SliderWithNumber label="Gamma IM" />
        </section>

        <section id="exponent" v-show="activeTabMain === 'exponent'" role="tabpanel">
          <SliderWithNumber label="Z Exponent RE" />
          <SliderWithNumber label="Z Exponent IM" />
          <SliderWithNumber label="C Exponent RE" />
          <SliderWithNumber label="C Exponent IM" />
        </section>

        <section id="bailout" v-show="activeTabMain === 'bailout'" role="tabpanel">
          <SliderWithNumber label="Bailout^2" />
          <SliderWithNumber label="Esc. Criteria Coeff." />
        </section>

        <section id="view" v-show="activeTabMain === 'view'" role="tabpanel">
          <SliderWithNumber label="Offset X" />
          <SliderWithNumber label="Offset Y" />
          <SliderWithNumber label="Zoom" :min="-7" :max="7" :step="0.01" :default-value="0" />
          <SliderWithNumber label="Max Iterations" :min="1" :max="500" :step="1" :default-value="100" />
          <SliderWithNumber label="Gamma Correction" :min="0.15" :max="2" :step="0.05" :default-value="1" />
        </section>
      </div>
    </section>

    <section class="screen-area">
      <canvas id="screen"></canvas>
    </section>

    <section class="pagtabok-panel">
      <label for="re">RE</label>
      <label for="im">IM</label>

      <template v-for="(pagtabokLabel, idx) in pagtabokLabels" :key="pagtabokLabel">
        <label :for="pagtabokLabelsId[idx]">{{ pagtabokLabel }}</label>
        <input v-model.number="pagtabokCtx[pagtabokLabel].re" type="range" :id="pagtabokLabelsId[idx]" min="0" max="1"
          value="0" step="0.0000001" />
        <input v-model.number="pagtabokCtx[pagtabokLabel].im" type="range" :id="pagtabokLabelsIdIm[idx]" min="0" max="1"
          value="0" step="0.0000001" />
      </template>

      <div v-for="n in 2" :key="n" class="endpoint-labels">
        <span>CONSTANT</span>
        <span>PARAMETERIZED</span>
      </div>
    </section>
  </main>
</template>

<style scoped>
main {
  display: grid;
  grid-template-columns: repeat(2, 1fr);
  grid-template-rows: repeat(2, 1fr);
  grid-template-areas:
    "main-pane canvas"
    "pagtabok canvas";

  >* {
    border: var(--default-border-thin);
  }
}

.main-pane {
  display: grid;
  grid-template-rows: auto 1fr;
  grid-area: main-pane;
  gap: 0.5rem;
}

.screen-area {
  grid-area: canvas;
  display: grid;
  place-items: center;
  background-color: var(--darkest);

  >#screen {
    image-rendering: pixelated;
    image-rendering: crisp-edges;

    width: 100%;
    height: auto;
    aspect-ratio: 16 / 9;
  }
}

.pagtabok-panel {
  display: grid;
  grid-area: pagtabok;
  grid-template-columns: 0.5fr repeat(2, 1fr);
  grid-template-rows: repeat(7, 1fr);
  background-color: var(--mid-light);
  padding: 8px;
  gap: 8px;
  align-items: center;

  >* {
    background-color: inherit;
  }

  >label[for='re'] {
    grid-column-start: 2;
  }

  /* Slider Override */
  input[type='range'] {
    &::-moz-range-thumb {
      background: var(--mid-dark);
    }

    &::-webkit-slider-thumb {
      background: var(--mid-dark);
    }
  }

  .endpoint-labels {
    display: grid;
    grid-template-columns: repeat(2, 1fr);

    &:first-of-type {
      grid-column-start: 2;
    }

    >* {
      background-color: inherit;
      font-size: 13.5px;
    }

    >span:last-of-type {
      text-align: right;
    }
  }
}

/* main pane styles */
.tab-header {
  display: grid;
  grid-template-columns: repeat(5, minmax(0, 1fr));

  &>button {
    font-family: 'Press Start 2P', sans-serif;
    border-radius: 0;
    font-size: 24px;
    padding: 2px 16px;
    border-right: 0;
    overflow: hidden;
    text-overflow: ellipsis;
  }
}
</style>
