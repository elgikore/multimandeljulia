<script setup lang="ts">
import { convertToKebabCase } from '@/helpers/convertToKebabCase'
import { computed } from 'vue'

const props = withDefaults(
  defineProps<{
    label: string
    hideLabel?: boolean
  }>(),
  {
    hideLabel: false
  }
)

const value = defineModel<number>({ default: 0 })
const labelFormattedId = computed(() => {
  const formatted = convertToKebabCase(props.label)

  return props.hideLabel ? formatted + '-hidden' : formatted
})
</script>

<template>
  <div class="pagtabok-label">
    <label v-if="!hideLabel" :for="labelFormattedId">{{ label }}</label>
    <input v-model.number="value" type="range" :id="labelFormattedId" :min="0" :max="1" :value="value"
      step="0.0000001" />
  </div>
</template>

<style scoped>
.pagtabok-label {
  display: grid;
  grid-template-columns: repeat(2, 1fr);
  align-items: center;
  gap: 1rem;
}
</style>
