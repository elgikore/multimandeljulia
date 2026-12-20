<script setup lang="ts">
import { clamp } from '@/helpers/clamp'
import { convertToKebabCase } from '@/helpers/convertToKebabCase'
import { computed, watch } from 'vue'

const props = withDefaults(
  defineProps<{
    label: string
    min?: number
    max?: number
    defaultValue?: number
    step?: number
  }>(),
  {
    min: -100,
    max: 100,
    defaultValue: 0,
    step: 0.0000001,
  },
)

const value = defineModel<number>({ default: 0 })
const labelFormatted = computed(() => convertToKebabCase(props.label))

// Make sure that if default value is not defined, the default value shouldnt be higher or lower than min or max
value.value = clamp(props.defaultValue, props.min, props.max)

// Functions
const increment = () => (value.value = Math.min(value.value + props.step, props.max))
const decrement = () => (value.value = Math.max(value.value - props.step, props.min))

// Always round off to step decimal places and clamp
watch(value, () => {
  // Log10 determines the exponent ("number of places"), round down, and remove negative sign for decimals
  // It is either 0 or lower since this only deals with decimal places
  const decimalPlaces = Math.max(0, Math.abs(Math.floor(Math.log10(props.step))))

  value.value = clamp(Number(value.value.toFixed(decimalPlaces)), props.min, props.max)
})
</script>

<template>
  <div class="main-label">
    <label :for="labelFormatted">{{ label }}</label>
    <input
      v-model.number="value"
      type="range"
      :id="labelFormatted"
      :min="min"
      :max="max"
      :value="value"
      step="any"
    />

    <div class="spinner">
      <input
        v-model.number="value"
        type="number"
        :id="labelFormatted"
        name="price"
        :min="min"
        :max="max"
        :value="value"
        :step="props.step"
      />
      <button type="button" @click="increment()">+</button>
      <button type="button" @click="decrement()">-</button>
    </div>
  </div>
</template>

<style scoped>
.main-label {
  display: grid;
  grid-template-columns: repeat(3, max-content);
  align-items: center;
  gap: 1rem;
}

.spinner {
  display: inline-grid;
  grid-template-columns: 1fr auto auto;
  gap: 2px;
}
</style>
